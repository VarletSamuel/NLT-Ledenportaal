using Ledenportaal.Api.Data;
using Ledenportaal.Api.Security;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Ledenportaal.Api.Features;

public static class MemberEndpoints
{
    public static void MapMembers(this IEndpointRouteBuilder api)
    {
        api.MapGet("/members", List);
        api.MapPost("/members", Create).RequireAuthorization(Policies.Manager);

        var member = api.MapGroup("/members/{memberId:int}").AddEndpointFilter(Requests.RequireMemberAccess);
        member.MapGet("", Get);
        member.MapPut("", Update).RequireAuthorization(Policies.Manager);
        member.MapPost("/guardians", AddGuardian).RequireAuthorization(Policies.Manager);
        member.MapPut("/guardians/{guardianId:int}", UpdateGuardian).RequireAuthorization(Policies.Manager);
        member.MapDelete("/guardians/{guardianId:int}", RemoveGuardian).RequireAuthorization(Policies.Manager);
    }

    private static async Task<Ok<MemberListItem[]>> List(AppDb db, MemberAccess access, Clock clock)
    {
        var today = clock.Today;
        var seasonId = (await access.CurrentSeasonAsync())?.Id;
        var members = await (await access.VisibleMembersAsync()).AsNoTracking()
            .OrderBy(m => m.LastName).ThenBy(m => m.FirstName)
            .Select(m => new
            {
                m.Id, m.FirstName, m.LastName, m.BirthDate, m.LeftOn, m.ConsentDate,
                Groups = m.Memberships.Where(ms => ms.SeasonId == seasonId && (ms.EndDate == null || ms.EndDate >= today))
                    .OrderBy(ms => ms.Group.SortOrder).Select(ms => new PersonItem(ms.GroupId, ms.Group.Name)).ToArray(),
                LastStep = m.Trajectory.OrderByDescending(s => s.DecisionDate).ThenByDescending(s => s.Id)
                    .Select(s => new { s.StageCode, s.DecisionCode }).FirstOrDefault(),
                LastReport = m.Reports.Max(r => (DateTime?)r.CreatedAt),
            })
            .ToListAsync();

        return TypedResults.Ok(members.Select(m => new MemberListItem(
            m.Id, m.FirstName, m.LastName, m.BirthDate, m.LeftOn, m.Groups,
            m.LastStep is { DecisionCode: not DecisionCodes.Stop } step ? step.StageCode : null,
            m.ConsentDate is not null,
            m.LastReport is { } at ? DateOnly.FromDateTime(at) : null)).ToArray());
    }

    private static async Task<Results<Ok<MemberDossier>, ProblemHttpResult>> Get(int memberId, Dossiers dossiers) =>
        await dossiers.GetAsync(memberId) is { } dossier ? TypedResults.Ok(dossier) : Answers.NotFound();

    private static async Task<Ok<int>> Create(MemberInput input, AppDb db)
    {
        var member = new Member();
        Apply(input, member);
        db.Members.Add(member);
        await db.SaveChangesAsync();
        return TypedResults.Ok(member.Id);
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Update(int memberId, MemberInput input, AppDb db, Clock clock)
    {
        var member = await db.Members.Include(m => m.Memberships).ThenInclude(m => m.Season).SingleAsync(m => m.Id == memberId);
        Apply(input, member);

        // Someone who leaves the club also leaves their groups, and isn't in next season's groups any more.
        if (member.LeftOn is { } leftOn)
        {
            db.GroupMemberships.RemoveRange(member.Memberships.Where(m => m.StartDate > leftOn && m.StartDate > clock.Today).ToList());
            // With an earlier date it is more likely a typing error, so nothing that already happened is deleted.
            if (member.Memberships.FirstOrDefault(m => m.StartDate > leftOn && m.StartDate <= clock.Today) is { } later)
                return Answers.Conflict($"Dit lid zit vanaf {Formats.Date(later.StartDate)} nog in een groep. Verwijder die groep eerst of kies een latere einddatum.");
            foreach (var membership in member.Memberships.Where(m => m.StartDate <= leftOn && (m.EndDate ?? m.Season.EndDate) > leftOn))
                membership.EndDate = leftOn;
        }

        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    public static void Apply(MemberInput input, Member member)
    {
        member.FirstName = input.FirstName;
        member.LastName = input.LastName;
        member.BirthDate = input.BirthDate!.Value;
        member.Gender = input.Gender;
        member.Email = input.Email;
        member.Phone = input.Phone;
        member.JoinedOn = input.JoinedOn!.Value;
        member.LeftOn = input.LeftOn;
        member.ConsentDate = input.ConsentDate;
        member.ConsentGivenBy = input.ConsentGivenBy;
    }

    // ----------------------------------------------------------- parents

    private static async Task<Results<NoContent, ProblemHttpResult>> AddGuardian(int memberId, GuardianInput input, AppDb db)
    {
        var guardian = await FindOrCreateGuardianAsync(input, db);
        if (guardian.Id != 0 && await db.MemberGuardians.AnyAsync(g => g.MemberId == memberId && g.GuardianId == guardian.Id))
            return Answers.Conflict($"{guardian.FirstName} {guardian.LastName} staat al bij dit lid.");

        db.MemberGuardians.Add(new MemberGuardian
        {
            MemberId = memberId, Guardian = guardian, RelationCode = input.RelationCode, ReceivesReports = input.ReceivesReports,
        });
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    /// <summary>
    /// A parent with the same name and e-mail address is the same person: that is how brothers and sisters share a
    /// parent. Parents who share one mailbox stay two people, because their names differ.
    /// </summary>
    public static async Task<Guardian> FindOrCreateGuardianAsync(GuardianInput input, AppDb db)
    {
        var (first, last, email) = (input.FirstName.ToLower(), input.LastName.ToLower(), input.Email?.ToLower());
        bool Same(Guardian g) => g.FirstName.ToLower() == first && g.LastName.ToLower() == last && g.Email?.ToLower() == email;

        if (email is not null)
        {
            // Also look at what isn't saved yet: an import can add two children of the same parent at once.
            var known = db.Guardians.Local.FirstOrDefault(Same) ?? await db.Guardians.FirstOrDefaultAsync(g =>
                g.FirstName.ToLower() == first && g.LastName.ToLower() == last && g.Email != null && g.Email.ToLower() == email);
            if (known is not null) return known;
        }

        var guardian = new Guardian { FirstName = input.FirstName, LastName = input.LastName, Email = input.Email, Phone = input.Phone };
        db.Guardians.Add(guardian);
        return guardian;
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> UpdateGuardian(int memberId, int guardianId, GuardianInput input, AppDb db)
    {
        var link = await db.MemberGuardians.Include(g => g.Guardian).SingleOrDefaultAsync(g => g.MemberId == memberId && g.GuardianId == guardianId);
        if (link is null) return Answers.NotFound();

        (link.Guardian.FirstName, link.Guardian.LastName) = (input.FirstName, input.LastName);
        (link.Guardian.Email, link.Guardian.Phone) = (input.Email, input.Phone);
        (link.RelationCode, link.ReceivesReports) = (input.RelationCode, input.ReceivesReports);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> RemoveGuardian(int memberId, int guardianId, AppDb db)
    {
        var guardian = await db.Guardians.Include(g => g.Members).SingleOrDefaultAsync(g => g.Id == guardianId);
        if (guardian?.Members.SingleOrDefault(m => m.MemberId == memberId) is not { } link) return Answers.NotFound();

        db.MemberGuardians.Remove(link);
        // Don't keep the details of a parent who has no child at the club any more.
        if (guardian.Members.All(m => m.MemberId == memberId)) db.Guardians.Remove(guardian);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }
}
