using System.Security.Claims;
using Ledenportaal.Shared;

namespace Ledenportaal.Api.Security;

/// <summary>The person behind the current request.</summary>
public sealed class CurrentUser(IHttpContextAccessor http)
{
    private ClaimsPrincipal? Principal => http.HttpContext?.User;

    /// <summary>Null at startup and before signing in.</summary>
    public int? IdOrNull => int.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public int Id => IdOrNull ?? throw new InvalidOperationException("Nobody is signed in.");

    public string Name => Principal?.FindFirstValue(ClaimTypes.GivenName) ?? "";

    /// <summary>Head coach or admin: sees all members, and may change and delete everything.</summary>
    public bool IsManager => Principal is { } user && (user.IsInRole(RoleCodes.Admin) || user.IsInRole(RoleCodes.HeadCoach));
}
