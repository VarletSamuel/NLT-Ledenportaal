using Ledenportaal.Api.Data;
using Ledenportaal.Api.Security;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Ledenportaal.Api.Features;

public static class LookupEndpoints
{
    public static void MapLookups(this IEndpointRouteBuilder api)
    {
        api.MapGet("/lookups", Get);
        api.MapGet("/home", Home);
    }

    private static async Task<Ok<Lookups>> Get(AppDb db, MemberAccess access, CurrentUser me)
    {
        var seasonId = (await access.CurrentSeasonAsync())?.Id;
        var userId = me.Id;
        var ownGroupsOnly = !me.IsManager;

        return TypedResults.Ok(new Lookups(
            await db.Sports.OrderBy(s => s.SortOrder).Select(s => new SportItem(s.Code, s.Name, s.IsDiscipline)).ToArrayAsync(),
            await db.TestTypes.OrderBy(t => t.SortOrder).Select(t => new TestTypeItem(t.Code, t.Name, t.SportCode)).ToArrayAsync(),
            await List(db.FtpProtocols),
            await List(db.TrajectoryStages),
            await List(db.TrajectoryDecisions),
            await List(db.GuardianRelations),
            await db.Seasons.OrderByDescending(s => s.StartDate).Select(s => new SeasonItem(s.Id, s.Name, s.StartDate, s.EndDate)).ToArrayAsync(),
            seasonId,
            await db.Groups
                .Where(g => g.IsActive && (!ownGroupsOnly || g.Coaches.Any(c => c.SeasonId == seasonId && c.UserId == userId)))
                .OrderBy(g => g.SortOrder).ThenBy(g => g.Name).Select(g => new PersonItem(g.Id, g.Name)).ToArrayAsync(),
            await db.Users
                .Where(u => u.IsActive && u.Roles.Any(r => r.RoleCode == RoleCodes.Coach || r.RoleCode == RoleCodes.HeadCoach))
                .OrderBy(u => u.FirstName).ThenBy(u => u.LastName).Select(u => new PersonItem(u.Id, u.FirstName + " " + u.LastName)).ToArrayAsync(),
            // What was used most, so the usual pool and track are at the top.
            await db.Tests.GroupBy(t => t.Location).OrderByDescending(g => g.Count()).Select(g => g.Key).Take(20).ToArrayAsync(),
            await db.Tests.GroupBy(t => t.Weather).OrderByDescending(g => g.Count()).Select(g => g.Key).Take(20).ToArrayAsync()));
    }

    private static Task<CodeName[]> List<T>(IQueryable<T> list) where T : ListItem =>
        list.OrderBy(i => i.SortOrder).Select(i => new CodeName(i.Code, i.Name)).ToArrayAsync();

    private static async Task<Ok<HomePage>> Home(AppDb db, MemberAccess access, CurrentUser me, Clock clock)
    {
        var (today, userId, all) = (clock.Today, me.Id, me.IsManager);
        var seasonId = (await access.CurrentSeasonAsync())?.Id;
        var visible = await access.VisibleMembersAsync();

        var groups = await db.Groups
            .Where(g => g.IsActive && (all || g.Coaches.Any(c => c.SeasonId == seasonId && c.UserId == userId)))
            .OrderBy(g => g.SortOrder).ThenBy(g => g.Name)
            .Select(g => new HomeGroup(g.Id, g.Name,
                g.Memberships.Where(m => m.SeasonId == seasonId && (m.EndDate == null || m.EndDate >= today)).Select(m => m.MemberId).Distinct().Count(),
                g.Coaches.Where(c => c.SeasonId == seasonId).OrderBy(c => c.User.FirstName).Select(c => c.User.FirstName + " " + c.User.LastName).ToArray()))
            .ToArrayAsync();

        var tests = await visible.SelectMany(m => m.Tests)
            .OrderByDescending(t => t.TestDate).ThenByDescending(t => t.Id).Take(8).Select(Projections.Test).ToArrayAsync();

        return TypedResults.Ok(new HomePage(groups, tests, all ? await Attention(db, seasonId, today) : null));
    }

    private static async Task<HomeAttention> Attention(AppDb db, int? seasonId, DateOnly today)
    {
        var active = db.Members.Where(m => m.LeftOn == null || m.LeftOn >= today).OrderBy(m => m.LastName).ThenBy(m => m.FirstName);
        return new HomeAttention(
            await active.Where(m => !m.Memberships.Any(ms => ms.SeasonId == seasonId && (ms.EndDate == null || ms.EndDate >= today)))
                .Select(m => new PersonItem(m.Id, m.FirstName + " " + m.LastName)).ToArrayAsync(),
            await active.Where(m => m.ConsentDate == null)
                .Select(m => new PersonItem(m.Id, m.FirstName + " " + m.LastName)).ToArrayAsync(),
            await active.Where(m => m.Email == null && !m.Guardians.Any(g => g.ReceivesReports && g.Guardian.Email != null))
                .Select(m => new PersonItem(m.Id, m.FirstName + " " + m.LastName)).ToArrayAsync(),
            await db.Settings.Where(s => s.Key == "last_backup_at").Select(s => s.Value).SingleOrDefaultAsync());
    }
}
