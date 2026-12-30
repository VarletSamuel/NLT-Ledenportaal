using Ledenportaal.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Ledenportaal.Api.Security;

/// <summary>
/// Decides who may see which member. Everything that touches a member goes through this class.
///
/// The head coach and admins see everyone. A coach sees the members of the groups they coach this season, with
/// their whole history. When a member moves to another group, access moves along.
/// </summary>
public sealed class MemberAccess(AppDb db, CurrentUser me, Clock clock)
{
    private Season? currentSeason;
    private bool seasonLoaded;

    /// <summary>
    /// The season that started last, so between two seasons the coaches keep access. Before the very first season:
    /// the first one to come.
    /// </summary>
    public async Task<Season?> CurrentSeasonAsync()
    {
        if (seasonLoaded) return currentSeason;
        currentSeason = await db.Seasons.AsNoTracking().Where(s => s.StartDate <= clock.Today).OrderByDescending(s => s.StartDate).FirstOrDefaultAsync()
                     ?? await db.Seasons.AsNoTracking().OrderBy(s => s.StartDate).FirstOrDefaultAsync();
        seasonLoaded = true;
        return currentSeason;
    }

    public async Task<IQueryable<Member>> VisibleMembersAsync()
    {
        if (me.IsManager) return db.Members;

        var (userId, today) = (me.Id, clock.Today);
        var seasonId = (await CurrentSeasonAsync())?.Id;
        return db.Members.Where(m => m.Memberships.Any(ms =>
            ms.SeasonId == seasonId && (ms.EndDate == null || ms.EndDate >= today) &&
            ms.Group.Coaches.Any(c => c.SeasonId == seasonId && c.UserId == userId)));
    }

    public async Task<bool> CanSeeAsync(int memberId) => await (await VisibleMembersAsync()).AnyAsync(m => m.Id == memberId);

    /// <summary>Shared feedback and feedback for coaches for everyone here; the third level only for managers and its author.</summary>
    public IQueryable<Feedback> VisibleFeedback(IQueryable<Feedback> feedback)
    {
        if (me.IsManager) return feedback;
        var userId = me.Id;
        return feedback.Where(f => f.Visibility != Shared.FeedbackVisibility.HeadCoach || f.AuthorId == userId);
    }
}

/// <summary>Today, in Belgium. A server usually runs on UTC, where the day starts later.</summary>
public sealed class Clock(TimeProvider time)
{
    private static readonly TimeZoneInfo Belgium = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), Belgium).DateTime);
    public DateTime UtcNow => time.GetUtcNow().UtcDateTime;
}
