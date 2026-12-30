using System.Security.Claims;
using Ledenportaal.Api.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Ledenportaal.Api.Security;

public static class AppClaims
{
    /// <summary>Present as long as someone still has a temporary password.</summary>
    public const string MustChangePassword = "must_change_password";

    /// <summary>The secret for a phone that is being connected.</summary>
    public const string NewAuthenticatorKey = "new_authenticator_key";
}

/// <summary>Puts the name and roles in the session cookie.</summary>
public sealed class AppClaimsFactory(UserManager<User> users, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<User>(users, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(User user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new(ClaimTypes.GivenName, $"{user.FirstName} {user.LastName}"));
        identity.AddClaims(user.Roles.Select(r => new Claim(identity.RoleClaimType, r.RoleCode)));
        if (user.MustChangePassword) identity.AddClaim(new(AppClaims.MustChangePassword, "1"));
        return identity;
    }
}

public sealed class AppSignInManager(
    UserManager<User> users, IHttpContextAccessor context, IUserClaimsPrincipalFactory<User> claims, IOptions<IdentityOptions> options,
    ILogger<SignInManager<User>> logger, IAuthenticationSchemeProvider schemes, IUserConfirmation<User> confirmation)
    : SignInManager<User>(users, context, claims, options, logger, schemes, confirmation)
{
    /// <summary>Someone can only log in with an active account and at least one role that allows it.</summary>
    public override Task<bool> CanSignInAsync(User user) =>
        Task.FromResult(user.IsActive && user.Roles.Any(r => r.Role.CanLogIn));

    /// <summary>After a correct password: signs in, or remembers who it was and asks for the second step.</summary>
    public Task<SignInResult> ContinueAfterPasswordAsync(User user) => SignInOrTwoFactorAsync(user, isPersistent: true);

    /// <summary>
    /// Remembers for a few minutes who gave the right password, without signing them in. The secret for the phone belongs
    /// to this one login until a code proves that the phone has it. So nobody else who knows the password can read it.
    /// </summary>
    public Task RememberForTwoFactorSetupAsync(User user)
    {
        var identity = new ClaimsIdentity(IdentityConstants.TwoFactorUserIdScheme);
        identity.AddClaim(new(ClaimTypes.Name, user.Id.ToString()));
        identity.AddClaim(new(Options.ClaimsIdentity.SecurityStampClaimType, user.SecurityStamp));  // Identity checks this when it reads the cookie
        identity.AddClaim(new(AppClaims.NewAuthenticatorKey, UserManager.GenerateNewAuthenticatorKey()));
        return Context.SignInAsync(IdentityConstants.TwoFactorUserIdScheme, new ClaimsPrincipal(identity));
    }

    public async Task<string?> GetNewAuthenticatorKeyAsync() =>
        (await Context.AuthenticateAsync(IdentityConstants.TwoFactorUserIdScheme)).Principal?.FindFirstValue(AppClaims.NewAuthenticatorKey);
}
