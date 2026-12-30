using System.Security.Cryptography;
using System.Text;
using Ledenportaal.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ledenportaal.Api.Security;

/// <summary>
/// Lets ASP.NET Core Identity work with our own users table. Identity does the parts that are easy to get wrong
/// (password hashing, lockout, two-step codes); this class only reads and writes the columns.
/// </summary>
public sealed class UserStore(AppDb db) :
    IUserPasswordStore<User>, IUserEmailStore<User>, IUserLockoutStore<User>, IUserSecurityStampStore<User>,
    IUserTwoFactorStore<User>, IUserAuthenticatorKeyStore<User>, IUserTwoFactorRecoveryCodeStore<User>
{
    private IQueryable<User> Users => db.Users.Include(u => u.Roles).ThenInclude(r => r.Role).Include(u => u.RecoveryCodes);

    public async Task<IdentityResult> CreateAsync(User user, CancellationToken ct)
    {
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return IdentityResult.Success;
    }

    public async Task<IdentityResult> UpdateAsync(User user, CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
        return IdentityResult.Success;
    }

    /// <summary>Tests and feedback refer to their coach, so accounts are switched off instead of deleted.</summary>
    public Task<IdentityResult> DeleteAsync(User user, CancellationToken ct) => throw new NotSupportedException();

    public Task<User?> FindByIdAsync(string userId, CancellationToken ct) =>
        int.TryParse(userId, out var id) ? Users.SingleOrDefaultAsync(u => u.Id == id, ct) : Task.FromResult<User?>(null);

    // The e-mail address is the user name.
    public Task<User?> FindByNameAsync(string normalizedUserName, CancellationToken ct) => FindByEmailAsync(normalizedUserName, ct);
    public Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken ct) =>
        Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, ct);

    public Task<string> GetUserIdAsync(User user, CancellationToken ct) => Task.FromResult(user.Id.ToString());
    public Task<string?> GetUserNameAsync(User user, CancellationToken ct) => Task.FromResult<string?>(user.Email);
    public Task SetUserNameAsync(User user, string? userName, CancellationToken ct) => Set(() => user.Email = userName ?? "");
    public Task<string?> GetNormalizedUserNameAsync(User user, CancellationToken ct) => Task.FromResult<string?>(user.NormalizedEmail);
    public Task SetNormalizedUserNameAsync(User user, string? normalizedName, CancellationToken ct) => Set(() => user.NormalizedEmail = normalizedName ?? "");

    public Task<string?> GetEmailAsync(User user, CancellationToken ct) => Task.FromResult<string?>(user.Email);
    public Task SetEmailAsync(User user, string? email, CancellationToken ct) => Set(() => user.Email = email ?? "");
    public Task<string?> GetNormalizedEmailAsync(User user, CancellationToken ct) => Task.FromResult<string?>(user.NormalizedEmail);
    public Task SetNormalizedEmailAsync(User user, string? normalizedEmail, CancellationToken ct) => Set(() => user.NormalizedEmail = normalizedEmail ?? "");
    public Task<bool> GetEmailConfirmedAsync(User user, CancellationToken ct) => Task.FromResult(true);  // an admin created the account
    public Task SetEmailConfirmedAsync(User user, bool confirmed, CancellationToken ct) => Task.CompletedTask;

    public Task<string?> GetPasswordHashAsync(User user, CancellationToken ct) => Task.FromResult(user.PasswordHash);
    public Task SetPasswordHashAsync(User user, string? passwordHash, CancellationToken ct) => Set(() => user.PasswordHash = passwordHash);
    public Task<bool> HasPasswordAsync(User user, CancellationToken ct) => Task.FromResult(user.PasswordHash is not null);

    public Task<string?> GetSecurityStampAsync(User user, CancellationToken ct) => Task.FromResult<string?>(user.SecurityStamp);
    public Task SetSecurityStampAsync(User user, string stamp, CancellationToken ct) => Set(() => user.SecurityStamp = stamp);

    public Task<bool> GetLockoutEnabledAsync(User user, CancellationToken ct) => Task.FromResult(true);
    public Task SetLockoutEnabledAsync(User user, bool enabled, CancellationToken ct) => Task.CompletedTask;
    public Task<DateTimeOffset?> GetLockoutEndDateAsync(User user, CancellationToken ct) => Task.FromResult<DateTimeOffset?>(user.LockedUntil);
    public Task SetLockoutEndDateAsync(User user, DateTimeOffset? end, CancellationToken ct) => Set(() => user.LockedUntil = end?.UtcDateTime);
    public Task<int> GetAccessFailedCountAsync(User user, CancellationToken ct) => Task.FromResult(user.FailedLoginCount);
    public Task<int> IncrementAccessFailedCountAsync(User user, CancellationToken ct) => Task.FromResult(++user.FailedLoginCount);
    public Task ResetAccessFailedCountAsync(User user, CancellationToken ct) => Set(() => user.FailedLoginCount = 0);

    public Task<bool> GetTwoFactorEnabledAsync(User user, CancellationToken ct) => Task.FromResult(user.TwoFactorEnabled);
    public Task SetTwoFactorEnabledAsync(User user, bool enabled, CancellationToken ct) => Set(() => user.TwoFactorEnabled = enabled);
    public Task<string?> GetAuthenticatorKeyAsync(User user, CancellationToken ct) => Task.FromResult(user.AuthenticatorKey);
    public Task SetAuthenticatorKeyAsync(User user, string key, CancellationToken ct) => Set(() => user.AuthenticatorKey = key);

    public Task ReplaceCodesAsync(User user, IEnumerable<string> recoveryCodes, CancellationToken ct) => Set(() =>
    {
        user.RecoveryCodes.Clear();
        user.RecoveryCodes.AddRange(recoveryCodes.Select(code => new UserRecoveryCode { UserId = user.Id, CodeHash = Hash(code) }));
    });

    public Task<bool> RedeemCodeAsync(User user, string code, CancellationToken ct)
    {
        var hash = Hash(code);
        return Task.FromResult(user.RecoveryCodes.RemoveAll(c => c.CodeHash == hash) > 0);
    }

    public Task<int> CountCodesAsync(User user, CancellationToken ct) => Task.FromResult(user.RecoveryCodes.Count);

    public void Dispose() { }

    // Recovery codes are long and random, so one plain hash is enough. Dashes and capitals don't matter when typing one.
    private static string Hash(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code.Replace("-", "").Trim().ToUpperInvariant())));

    private static Task Set(Action change)
    {
        change();
        return Task.CompletedTask;
    }
}
