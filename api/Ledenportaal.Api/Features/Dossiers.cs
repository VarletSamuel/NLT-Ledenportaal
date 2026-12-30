using Ledenportaal.Api.Data;
using Ledenportaal.Api.Security;
using Ledenportaal.Shared;
using Microsoft.EntityFrameworkCore;

namespace Ledenportaal.Api.Features;

/// <summary>Collects everything about one member, for the member page, the report and the export.</summary>
public sealed class Dossiers(AppDb db, MemberAccess access, Corrections corrections, CurrentUser me)
{
    /// <summary>Null if the member doesn't exist or the person asking may not see them.</summary>
    public async Task<MemberDossier?> GetAsync(int memberId)
    {
        var member = await (await access.VisibleMembersAsync()).AsNoTracking().SingleOrDefaultAsync(m => m.Id == memberId);
        if (member is null) return null;

        var seesFamily = me.IsManager;
        var guardians = await db.MemberGuardians.Where(g => g.MemberId == memberId)
            .OrderBy(g => g.Guardian.LastName).ThenBy(g => g.Guardian.FirstName)
            .Select(g => new GuardianItem(g.GuardianId, g.Guardian.FirstName, g.Guardian.LastName, g.Guardian.Email, g.Guardian.Phone,
                g.RelationCode, g.ReceivesReports,
                // Brothers and sisters can be in a group that this coach has no access to.
                g.Guardian.Members.Where(o => seesFamily && o.MemberId != memberId).Select(o => o.Member.FirstName + " " + o.Member.LastName).ToArray()))
            .ToArrayAsync();

        var memberships = await db.GroupMemberships.Where(m => m.MemberId == memberId)
            .OrderByDescending(m => m.StartDate).ThenBy(m => m.Group.SortOrder)
            .Select(m => new MembershipItem(m.Id, m.GroupId, m.Group.Name, m.SeasonId, m.Season.Name, m.Season.EndDate, m.StartDate, m.EndDate,
                m.Group.Coaches.Where(c => c.SeasonId == m.SeasonId).OrderBy(c => c.User.FirstName).Select(c => c.User.FirstName + " " + c.User.LastName).ToArray()))
            .ToArrayAsync();

        return new MemberDossier(
            member.Id, member.FirstName, member.LastName, member.BirthDate, member.Gender, member.Email, member.Phone,
            member.JoinedOn, member.LeftOn, member.ConsentDate, member.ConsentGivenBy,
            guardians,
            memberships,
            await db.TrajectorySteps.Where(s => s.MemberId == memberId)
                .OrderByDescending(s => s.DecisionDate).ThenByDescending(s => s.Id).Select(Projections.Trajectory).ToArrayAsync(),
            await corrections.MarkAsync(await db.Tests.Where(t => t.MemberId == memberId)
                .OrderByDescending(t => t.TestDate).ThenByDescending(t => t.Id).Select(Projections.Test).ToArrayAsync(),
                "tests", t => t.Id, (t, can) => t with { CanEdit = can }),
            await corrections.MarkAsync(await db.CompetitionResults.Where(r => r.MemberId == memberId)
                .OrderByDescending(r => r.Competition.CompetitionDate).ThenByDescending(r => r.Id).Select(Projections.Result).ToArrayAsync(),
                "competition_results", r => r.Id, (r, can) => r with { CanEdit = can }),
            await corrections.MarkAsync(await access.VisibleFeedback(db.Feedback).Where(f => f.MemberId == memberId)
                .OrderByDescending(f => f.FeedbackDate).ThenByDescending(f => f.Id).Select(Projections.Feedback).ToArrayAsync(),
                "feedback", f => f.Id, (f, can) => f with { CanEdit = can }),
            await db.Reports.Where(r => r.MemberId == memberId && seesFamily)
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new ReportItem(r.Id, r.PeriodStart, r.PeriodEnd, r.FileName, r.Recipients,
                    r.CreatedByUser.FirstName + " " + r.CreatedByUser.LastName, r.CreatedAt))
                .ToArrayAsync());
    }
}
