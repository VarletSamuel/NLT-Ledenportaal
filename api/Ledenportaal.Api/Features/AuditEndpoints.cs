using Ledenportaal.Api.Data;
using Ledenportaal.Api.Security;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Ledenportaal.Api.Features;

public static class AuditEndpoints
{
    private const int PageSize = 100;

    public static void MapAudit(this IEndpointRouteBuilder api) => api.MapGet("/audit", List).RequireAuthorization(Policies.Admin);

    /// <summary>The newest lines first. For the next page, give the number of the last line as "before".</summary>
    private static async Task<Ok<AuditItem[]>> List(long? before, string? action, AppDb db) =>
        TypedResults.Ok(await db.AuditLog
            .Where(a => (before == null || a.Id < before) && (action == null || a.Action == action))
            .OrderByDescending(a => a.Id).Take(PageSize)
            .Select(a => new AuditItem(a.Id, a.OccurredAt, a.User == null ? null : a.User.FirstName + " " + a.User.LastName, a.Action, a.Entity, a.EntityId, a.MemberId,
                db.Members.Where(m => m.Id == a.MemberId).Select(m => m.FirstName + " " + m.LastName).FirstOrDefault(), a.Details))
            .ToArrayAsync());
}
