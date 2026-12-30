using Ledenportaal.Shared;
using Microsoft.AspNetCore.Authorization;

namespace Ledenportaal.Api.Security;

public sealed class SecurityOptions
{
    /// <summary>Two-step login for the roles that need it. Only switched off for testing on your own computer.</summary>
    public bool RequireTwoFactor { get; set; } = true;

    /// <summary>True when the portal runs behind HTTPS: the cookies are then never sent over a plain connection.</summary>
    public bool Https { get; set; } = true;

    /// <summary>How many proxies stand between the visitor and the API. Needed to see the visitor's real address.</summary>
    public int ProxyCount { get; set; } = 1;

    /// <summary>Per address, per five minutes. On top of this, an account locks after five wrong passwords.</summary>
    public int LoginAttempts { get; set; } = 30;

    public int SessionHours { get; set; } = 12;
}

public static class Policies
{
    /// <summary>Signed in, also with a temporary password.</summary>
    public const string SignedIn = "signed_in";

    /// <summary>Head coach or admin.</summary>
    public const string Manager = "manager";

    public const string Admin = "admin";

    public const string LoginAttempts = "login_attempts";

    public static void Configure(AuthorizationOptions options)
    {
        // The default for every endpoint: a coach, head coach or admin who has set their own password.
        var staff = Ready(RoleCodes.Admin, RoleCodes.HeadCoach, RoleCodes.Coach);
        options.DefaultPolicy = staff;
        options.FallbackPolicy = staff;
        options.AddPolicy(SignedIn, policy => policy.RequireAuthenticatedUser());
        options.AddPolicy(Manager, Ready(RoleCodes.Admin, RoleCodes.HeadCoach));
        options.AddPolicy(Admin, Ready(RoleCodes.Admin));
    }

    private static AuthorizationPolicy Ready(params string[] roles) => new AuthorizationPolicyBuilder()
        .RequireRole(roles)
        .RequireAssertion(context => !context.User.HasClaim(c => c.Type == AppClaims.MustChangePassword))
        .Build();
}
