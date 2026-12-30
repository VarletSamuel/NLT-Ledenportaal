using Ledenportaal.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Ledenportaal.Api.Security;

/// <summary>
/// Decides who may change what was entered. The head coach and admins: everything. A coach: their own entries, until 24
/// hours after saving, and only as long as nobody else changed them. So a coach can't undo what the head coach decided.
/// Deleting is always for the head coach and admins.
/// </summary>
public sealed class Corrections(AppDb db, CurrentUser me, Clock clock)
{
    public static readonly TimeSpan Period = TimeSpan.FromHours(24);

    /// <summary>Sets on every item whether this person may change it. The entity is the name of its table.</summary>
    public async Task<T[]> MarkAsync<T>(T[] items, string entity, Func<T, int> id, Func<T, bool, T> mark)
    {
        if (items.Length == 0) return items;
        if (me.IsManager) return [.. items.Select(i => mark(i, true))];
        var own = (await Own(entity).ToListAsync()).ToHashSet();
        return [.. items.Select(i => mark(i, own.Contains(id(i))))];
    }

    /// <summary>Null if this person may change it, otherwise the answer that says why not.</summary>
    public async Task<ProblemHttpResult?> RefuseAsync(string entity, int id) =>
        me.IsManager || await Own(entity).ContainsAsync(id) ? null : Answers.Forbidden(
            "Dit kan alleen de hoofdtrainer nog wijzigen. Zelf kun je dat tot 24 uur na het bewaren, als het je eigen invoer is en niemand anders ze gewijzigd heeft.");

    // The audit log knows who entered something and who changed it since.
    private IQueryable<int?> Own(string entity)
    {
        var (userId, since) = (me.Id, clock.UtcNow - Period);
        return db.AuditLog
            .Where(a => a.Entity == entity && a.Action == AuditActions.Create && a.UserId == userId && a.OccurredAt > since)
            .Where(a => !db.AuditLog.Any(o => o.Entity == entity && o.EntityId == a.EntityId && o.Action == AuditActions.Update && o.UserId != userId))
            .Select(a => a.EntityId);
    }
}
