using Ledenportaal.Shared;
using Microsoft.AspNetCore.Identity;

namespace Ledenportaal.Api.Security;

/// <summary>The messages of ASP.NET Core Identity, in the language of the app.</summary>
public sealed class DutchErrors : IdentityErrorDescriber
{
    public override IdentityError DefaultError() => new() { Code = nameof(DefaultError), Description = "Er ging iets mis. Probeer het opnieuw." };
    public override IdentityError DuplicateEmail(string email) => new() { Code = nameof(DuplicateEmail), Description = $"Er is al een account met het e-mailadres {email}." };
    public override IdentityError DuplicateUserName(string userName) => DuplicateEmail(userName);
    public override IdentityError InvalidEmail(string? email) => new() { Code = nameof(InvalidEmail), Description = "Dit is geen geldig e-mailadres." };
    public override IdentityError InvalidUserName(string? userName) => InvalidEmail(userName);
    public override IdentityError PasswordMismatch() => new() { Code = nameof(PasswordMismatch), Description = "Je huidige wachtwoord klopt niet." };
    public override IdentityError PasswordTooShort(int length) => new() { Code = nameof(PasswordTooShort), Description = $"Kies een wachtwoord van minstens {PasswordRules.MinLength} tekens." };
    public override IdentityError PasswordRequiresUniqueChars(int count) => new() { Code = nameof(PasswordRequiresUniqueChars), Description = "Kies een wachtwoord met meer verschillende tekens." };
}

public static class IdentityResults
{
    // An address that is taken is reported twice: as e-mail address and as user name.
    public static string Text(this IdentityResult result) => string.Join("\n", result.Errors.Select(e => e.Description).Distinct());
}
