using System.Security.Claims;
using Ledenportaal.Api.Data;
using Ledenportaal.Api.Security;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using QRCoder;

namespace Ledenportaal.Api.Features;

/// <summary>
/// Signing in. The session cookie is only given out after every step is done: password, and for admins and the
/// head coach also a code from their phone. In between, a short-lived second cookie remembers who gave the password.
/// </summary>
public static class AuthEndpoints
{
    // The same answer in every case, also when the account is blocked and the password was right. Otherwise it would show
    // which addresses have an account, and someone who keeps guessing would learn when they guessed right.
    private const string WrongLogin = "Het e-mailadres of wachtwoord klopt niet. Na vijf foute pogingen is een account een kwartier geblokkeerd.";
    private const string LockedOut = "Te veel foute pogingen. Probeer het over een kwartier opnieuw.";
    private const string Expired = "Het duurde te lang. Log opnieuw in met je wachtwoord.";
    private const string WrongCode = "Die code klopt niet. Kijk of de tijd op je telefoon juist staat en probeer de volgende code.";

    // A hash of nothing in particular, see Login.
    private static readonly string UnusedHash = new PasswordHasher<User>().HashPassword(new User(), Guid.NewGuid().ToString());

    public static void MapAuth(this IEndpointRouteBuilder api)
    {
        var auth = api.MapGroup("/auth");
        auth.MapGet("/me", Me).AllowAnonymous();
        auth.MapPost("/logout", Logout).AllowAnonymous();

        var attempts = auth.MapGroup("").RequireRateLimiting(Policies.LoginAttempts);
        attempts.MapPost("/login", Login).AllowAnonymous();
        attempts.MapPost("/two-factor", TwoFactor).AllowAnonymous();
        attempts.MapPost("/two-factor/setup", SetUpTwoFactor).AllowAnonymous();
        attempts.MapPost("/two-factor/confirm", ConfirmTwoFactor).AllowAnonymous();
        attempts.MapPost("/recovery-code", RecoveryCode).AllowAnonymous();

        // Also for someone who still has to change their temporary password.
        attempts.MapPost("/password", ChangePassword).RequireAuthorization(Policies.SignedIn);
        attempts.MapPost("/recovery-codes", ReplaceRecoveryCodes).RequireAuthorization();
        attempts.MapPost("/new-phone", NewPhone).RequireAuthorization();
    }

    private static async Task<Ok<Me?>> Me(ClaimsPrincipal principal, UserManager<User> users)
    {
        var user = await users.GetUserAsync(principal);
        return TypedResults.Ok<Me?>(user is null ? null : new Me(
            user.Id, $"{user.FirstName} {user.LastName}", user.Email, [.. user.Roles.OrderBy(r => r.Role.SortOrder).Select(r => r.RoleCode)],
            user.MustChangePassword, user.TwoFactorEnabled, user.RecoveryCodes.Count));
    }

    private static async Task<Results<Ok<LoginResult>, ProblemHttpResult>> Login(
        LoginInput input, UserManager<User> users, AppSignInManager signIn, AppDb db, Clock clock, IOptions<SecurityOptions> options)
    {
        var user = await users.FindByEmailAsync(input.Email);
        var isLocked = user is not null && await users.IsLockedOutAsync(user);
        if (user is null || isLocked || !await signIn.CanSignInAsync(user))
        {
            // Takes as long as a real check, so the time doesn't give it away either.
            users.PasswordHasher.VerifyHashedPassword(new User(), UnusedHash, input.Password);
            return await Refuse(user?.Id, isLocked, WrongLogin, db);
        }

        var password = await signIn.CheckPasswordSignInAsync(user, input.Password, lockoutOnFailure: true);
        if (!password.Succeeded) return await Refuse(user.Id, password.IsLockedOut, WrongLogin, db);

        if (options.Value.RequireTwoFactor && !user.TwoFactorEnabled && user.Roles.Any(r => r.Role.RequiresTwoFactor))
        {
            await signIn.RememberForTwoFactorSetupAsync(user);
            return TypedResults.Ok(new LoginResult(LoginStep.TwoFactorSetup));
        }

        var result = await signIn.ContinueAfterPasswordAsync(user);
        if (result.RequiresTwoFactor) return TypedResults.Ok(new LoginResult(LoginStep.TwoFactorCode));

        await RecordLogin(user, db, clock);
        return TypedResults.Ok(new LoginResult(LoginStep.Done));
    }

    private static async Task<Results<Ok<LoginResult>, ProblemHttpResult>> TwoFactor(CodeInput input, AppSignInManager signIn, AppDb db, Clock clock)
    {
        var user = await signIn.GetTwoFactorAuthenticationUserAsync();
        if (user is null) return Answers.Invalid(Expired);

        var result = await signIn.TwoFactorAuthenticatorSignInAsync(Digits(input.Code), isPersistent: true, rememberClient: input.RememberDevice);
        if (!result.Succeeded) return await Refuse(user.Id, result.IsLockedOut, result.IsLockedOut ? LockedOut : WrongCode, db);

        await RecordLogin(user, db, clock);
        return TypedResults.Ok(new LoginResult(LoginStep.Done));
    }

    private static async Task<Results<Ok<LoginResult>, ProblemHttpResult>> RecoveryCode(CodeInput input, AppSignInManager signIn, AppDb db, Clock clock)
    {
        var user = await signIn.GetTwoFactorAuthenticationUserAsync();
        if (user is null) return Answers.Invalid(Expired);

        var result = await signIn.TwoFactorRecoveryCodeSignInAsync(input.Code);
        if (!result.Succeeded)
            return await Refuse(user.Id, result.IsLockedOut, result.IsLockedOut ? LockedOut : "Die herstelcode klopt niet of is al gebruikt.", db);

        await RecordLogin(user, db, clock);
        return TypedResults.Ok(new LoginResult(LoginStep.Done));
    }

    private static async Task<Results<Ok<TwoFactorSetup>, ProblemHttpResult>> SetUpTwoFactor(AppSignInManager signIn)
    {
        // Someone who already has two-step login can't replace it with just a password.
        var user = await signIn.GetTwoFactorAuthenticationUserAsync();
        if (user is null || user.TwoFactorEnabled || await signIn.GetNewAuthenticatorKeyAsync() is not { } key) return Answers.Invalid(Expired);

        var link = $"otpauth://totp/{Uri.EscapeDataString("NLT Ledenportaal")}:{Uri.EscapeDataString(user.Email)}?secret={key}&issuer={Uri.EscapeDataString("NLT Ledenportaal")}";
        using var qrCode = new SvgQRCode(new QRCodeGenerator().CreateQrCode(link, QRCodeGenerator.ECCLevel.M));
        return TypedResults.Ok(new TwoFactorSetup(string.Join(' ', key.Chunk(4).Select(part => new string(part))), link, qrCode.GetGraphic(6)));
    }

    private static async Task<Results<Ok<RecoveryCodes>, ProblemHttpResult>> ConfirmTwoFactor(
        CodeInput input, HttpContext http, AppSignInManager signIn, UserManager<User> users, AppDb db, Clock clock)
    {
        var user = await signIn.GetTwoFactorAuthenticationUserAsync();
        if (user is null || user.TwoFactorEnabled || await signIn.GetNewAuthenticatorKeyAsync() is not { } key) return Answers.Invalid(Expired);

        user.AuthenticatorKey = key;  // saved below, once the code is right
        if (!await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, Digits(input.Code)))
            return Answers.Invalid(WrongCode);

        await users.SetTwoFactorEnabledAsync(user, true);
        var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        db.Log(AuditActions.TwoFactorEnabled, "users", user.Id, userId: user.Id);

        await http.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
        await signIn.SignInAsync(user, isPersistent: true);
        await RecordLogin(user, db, clock);
        return TypedResults.Ok(new RecoveryCodes([.. codes!]));
    }

    private static async Task<NoContent> Logout(AppSignInManager signIn, HttpContext http)
    {
        await http.SignOutAsync(IdentityConstants.ApplicationScheme);
        await http.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> ChangePassword(
        ChangePasswordInput input, ClaimsPrincipal principal, UserManager<User> users, AppSignInManager signIn, AppDb db)
    {
        if (input.NewPassword == input.CurrentPassword) return Answers.Invalid("Kies een ander wachtwoord dan je huidige.");

        var user = (await users.GetUserAsync(principal))!;
        var result = await users.ChangePasswordAsync(user, input.CurrentPassword, input.NewPassword);
        if (!result.Succeeded) return Answers.Invalid(result.Text());

        user.MustChangePassword = false;
        db.Log(AuditActions.PasswordChanged, "users", user.Id);
        await users.UpdateAsync(user);
        await signIn.RefreshSignInAsync(user);  // sessions on other devices end; this one goes on
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<RecoveryCodes>, ProblemHttpResult>> ReplaceRecoveryCodes(
        ConfirmPasswordInput input, ClaimsPrincipal principal, UserManager<User> users, AppDb db)
    {
        var user = (await users.GetUserAsync(principal))!;
        if (!user.TwoFactorEnabled) return Answers.Invalid("Inloggen in twee stappen staat niet aan voor jouw account.");
        if (!await users.CheckPasswordAsync(user, input.Password)) return Answers.Invalid("Je wachtwoord klopt niet.");

        db.Log(AuditActions.RecoveryCodesReplaced, "users", user.Id);
        var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        return TypedResults.Ok(new RecoveryCodes([.. codes!]));
    }

    /// <summary>For a new phone: switches two-step login off and signs out. The next login sets it up again.</summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> NewPhone(
        ConfirmPasswordInput input, ClaimsPrincipal principal, UserManager<User> users, AppSignInManager signIn, AppDb db)
    {
        var user = (await users.GetUserAsync(principal))!;
        if (!await users.CheckPasswordAsync(user, input.Password)) return Answers.Invalid("Je wachtwoord klopt niet.");

        db.Log(AuditActions.TwoFactorReset, "users", user.Id);
        await users.ClearTwoFactorAsync(user);
        await signIn.SignOutAsync();
        return TypedResults.NoContent();
    }

    /// <summary>Forgets the phone and the recovery codes, and ends all sessions.</summary>
    public static async Task ClearTwoFactorAsync(this UserManager<User> users, User user)
    {
        user.TwoFactorEnabled = false;
        user.AuthenticatorKey = null;
        user.RecoveryCodes.Clear();
        await users.UpdateSecurityStampAsync(user);
    }

    private static async Task<ProblemHttpResult> Refuse(int? userId, bool isLocked, string message, AppDb db)
    {
        db.Log(isLocked ? AuditActions.LoginLocked : AuditActions.LoginFailed, "users", userId);
        await db.SaveChangesAsync();
        return Answers.Invalid(message);
    }

    private static async Task RecordLogin(User user, AppDb db, Clock clock)
    {
        user.LastLoginAt = clock.UtcNow;
        db.Log(AuditActions.Login, "users", user.Id, userId: user.Id);
        await db.SaveChangesAsync();
    }

    private static string Digits(string code) => new([.. code.Where(char.IsAsciiDigit)]);
}
