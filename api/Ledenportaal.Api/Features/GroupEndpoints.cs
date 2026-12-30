using Ledenportaal.Api.Data;
using Ledenportaal.Api.Security;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Ledenportaal.Api.Features;

/// <summary>Seasons, groups, and who is in them. Only for the head coach and admins.</summary>
public static class GroupEndpoints
{
    public static void MapGroups(this IEndpointRouteBuilder api)
    {
        var manage = api.MapGroup("").RequireAuthorization(Policies.Manager);

        manage.MapPost("/seasons", CreateSeason);
        manage.MapPut("/seasons/{id:int}", UpdateSeason);
        manage.MapDelete("/seasons/{id:int}", DeleteSeason);

        manage.MapGet("/groups", ListGroups);
        manage.MapPost("/groups", CreateGroup);
        manage.MapPut("/groups/{id:int}", UpdateGroup);
        manage.MapDelete("/groups/{id:int}", DeleteGroup);
        manage.MapPut("/groups/{id:int}/coaches", SetCoaches);
        manage.MapPost("/groups/{id:int}/members", AddMembers);

        manage.MapPut("/memberships/{id:int}", UpdateMembership);
        manage.MapDelete("/memberships/{id:int}", DeleteMembership);
    }

    // ----------------------------------------------------------- seasons

    private static async Task<Results<Ok<int>, ProblemHttpResult>> CreateSeason(SeasonInput input, AppDb db)
    {
        if (await Overlapping(input, null, db) is { } other) return Answers.Conflict($"Deze periode overlapt met seizoen {other}.");

        var season = new Season { Name = input.Name, StartDate = input.StartDate!.Value, EndDate = input.EndDate!.Value };
        db.Seasons.Add(season);

        if (input.CopyFromSeasonId is { } from)
        {
            var coaches = await db.GroupCoaches.Where(c => c.SeasonId == from && c.User.IsActive && c.Group.IsActive).ToListAsync();
            db.GroupCoaches.AddRange(coaches.Select(c => new GroupCoach { GroupId = c.GroupId, UserId = c.UserId, Season = season }));

            // Everyone who was still in the group at the end of that season and hasn't left the club.
            var members = await db.GroupMemberships
                .Where(m => m.SeasonId == from && m.Group.IsActive && (m.EndDate == null || m.EndDate >= m.Season.EndDate))
                .Where(m => m.Member.LeftOn == null || m.Member.LeftOn >= season.StartDate)
                .Select(m => new { m.MemberId, m.GroupId }).Distinct().ToListAsync();
            db.GroupMemberships.AddRange(members.Select(m =>
                new GroupMembership { MemberId = m.MemberId, GroupId = m.GroupId, Season = season, StartDate = season.StartDate }));
        }

        await db.SaveChangesAsync();
        return TypedResults.Ok(season.Id);
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> UpdateSeason(int id, SeasonInput input, AppDb db)
    {
        if (await db.Seasons.FindAsync(id) is not { } season) return Answers.NotFound();
        if (await Overlapping(input, id, db) is { } other) return Answers.Conflict($"Deze periode overlapt met seizoen {other}.");
        var (start, end) = (input.StartDate!.Value, input.EndDate!.Value);
        if (await db.GroupMemberships.AnyAsync(m => m.SeasonId == id && (m.StartDate < start || m.StartDate > end || m.EndDate > end)))
            return Answers.Conflict("Er zitten leden in een groep op een datum buiten deze periode.");

        (season.Name, season.StartDate, season.EndDate) = (input.Name, start, end);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteSeason(int id, AppDb db)
    {
        if (await db.Seasons.FindAsync(id) is not { } season) return Answers.NotFound();
        if (await db.GroupMemberships.AnyAsync(m => m.SeasonId == id)) return Answers.Conflict("Dit seizoen heeft al leden en kan niet weg.");

        db.GroupCoaches.RemoveRange(await db.GroupCoaches.Where(c => c.SeasonId == id).ToListAsync());
        db.Seasons.Remove(season);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static Task<string?> Overlapping(SeasonInput input, int? ownId, AppDb db) =>
        db.Seasons.Where(s => s.Id != ownId && s.StartDate <= input.EndDate && s.EndDate >= input.StartDate).Select(s => s.Name).FirstOrDefaultAsync();

    // ------------------------------------------------------------ groups

    private static async Task<Ok<GroupItem[]>> ListGroups(int seasonId, AppDb db) =>
        TypedResults.Ok(await db.Groups
            .OrderByDescending(g => g.IsActive).ThenBy(g => g.SortOrder).ThenBy(g => g.Name)
            .Select(g => new GroupItem(g.Id, g.Name, g.Description, g.SortOrder, g.IsActive,
                g.Coaches.Where(c => c.SeasonId == seasonId).OrderBy(c => c.User.FirstName)
                    .Select(c => new PersonItem(c.UserId, c.User.FirstName + " " + c.User.LastName)).ToArray(),
                g.Memberships.Where(m => m.SeasonId == seasonId).OrderBy(m => m.Member.LastName).ThenBy(m => m.Member.FirstName).ThenBy(m => m.StartDate)
                    .Select(m => new GroupMemberItem(m.Id, m.MemberId, m.Member.FirstName + " " + m.Member.LastName, m.Member.BirthDate, m.StartDate, m.EndDate)).ToArray()))
            .ToArrayAsync());

    private static async Task<Ok<int>> CreateGroup(GroupInput input, AppDb db)
    {
        var group = new Group { Name = input.Name, Description = input.Description, SortOrder = input.SortOrder, IsActive = input.IsActive };
        db.Groups.Add(group);
        await db.SaveChangesAsync();
        return TypedResults.Ok(group.Id);
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> UpdateGroup(int id, GroupInput input, AppDb db)
    {
        if (await db.Groups.FindAsync(id) is not { } group) return Answers.NotFound();
        (group.Name, group.Description, group.SortOrder, group.IsActive) = (input.Name, input.Description, input.SortOrder, input.IsActive);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteGroup(int id, AppDb db)
    {
        if (await db.Groups.FindAsync(id) is not { } group) return Answers.NotFound();
        if (await db.GroupMemberships.AnyAsync(m => m.GroupId == id))
            return Answers.Conflict("Deze groep heeft leden gehad en hoort bij hun geschiedenis. Zet de groep op niet actief.");

        db.GroupCoaches.RemoveRange(await db.GroupCoaches.Where(c => c.GroupId == id).ToListAsync());
        db.Groups.Remove(group);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> SetCoaches(int id, GroupCoachesInput input, AppDb db)
    {
        if (!await db.Groups.AnyAsync(g => g.Id == id) || !await db.Seasons.AnyAsync(s => s.Id == input.SeasonId)) return Answers.NotFound();

        var current = await db.GroupCoaches.Where(c => c.GroupId == id && c.SeasonId == input.SeasonId).ToListAsync();
        var added = input.UserIds.Distinct().Except(current.Select(c => c.UserId)).ToList();
        if (await db.Users.CountAsync(u => added.Contains(u.Id) && u.IsActive) != added.Count) return Answers.Invalid("Kies een trainer uit de lijst.");

        db.GroupCoaches.RemoveRange(current.Where(c => !input.UserIds.Contains(c.UserId)));
        db.GroupCoaches.AddRange(added.Select(userId => new GroupCoach { GroupId = id, SeasonId = input.SeasonId, UserId = userId }));
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    // ------------------------------------------------------- memberships

    private static async Task<Results<NoContent, ProblemHttpResult>> AddMembers(int id, GroupMembersInput input, AppDb db)
    {
        var season = await db.Seasons.FindAsync(input.SeasonId);
        if (season is null || !await db.Groups.AnyAsync(g => g.Id == id)) return Answers.NotFound();

        var start = input.StartDate!.Value;
        if (start < season.StartDate || start > season.EndDate)
            return Answers.Invalid($"De startdatum moet in seizoen {season.Name} liggen.");

        var members = await db.Members.Where(m => input.MemberIds.Contains(m.Id))
            .Include(m => m.Memberships.Where(ms => ms.SeasonId == season.Id && (ms.EndDate == null || ms.EndDate >= start))).ThenInclude(ms => ms.Group)
            .ToListAsync();

        foreach (var member in members)
        {
            var name = $"{member.FirstName} {member.LastName}";
            if (member.LeftOn < start) return Answers.Conflict($"{name} is gestopt op {Formats.Date(member.LeftOn.Value)}.");
            if (member.Memberships.Any(m => m.GroupId == id)) return Answers.Conflict($"{name} zit al in deze groep.");

            if (input.EndOtherGroups)
            {
                if (member.Memberships.FirstOrDefault(m => m.StartDate >= start) is { } later)
                    return Answers.Conflict($"{name} zit pas vanaf {Formats.Date(later.StartDate)} in {later.Group.Name}. Kies een latere startdatum, of verwijder die groep eerst.");
                foreach (var other in member.Memberships) other.EndDate = start.AddDays(-1);
            }
            db.GroupMemberships.Add(new GroupMembership { MemberId = member.Id, GroupId = id, SeasonId = season.Id, StartDate = start });
        }
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> UpdateMembership(int id, MembershipDatesInput input, AppDb db)
    {
        var membership = await db.GroupMemberships.Include(m => m.Season).SingleOrDefaultAsync(m => m.Id == id);
        if (membership is null) return Answers.NotFound();
        if (input.StartDate < membership.Season.StartDate || (input.EndDate ?? input.StartDate) > membership.Season.EndDate)
            return Answers.Invalid($"De datums moeten in seizoen {membership.Season.Name} liggen.");

        (membership.StartDate, membership.EndDate) = (input.StartDate!.Value, input.EndDate);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteMembership(int id, AppDb db)
    {
        if (await db.GroupMemberships.FindAsync(id) is not { } membership) return Answers.NotFound();
        db.GroupMemberships.Remove(membership);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }
}
