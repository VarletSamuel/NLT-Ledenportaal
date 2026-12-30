using System.Security.Cryptography;
using Ledenportaal.Api.Data;
using Ledenportaal.Api.Security;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ledenportaal.Api.Features;

/// <summary>Accounts, for admins only.</summary>
public static class UserEndpoints
{
    public static void MapUsers(this IEndpointRouteBuilder api)
    {
        var users = api.MapGroup("/users").RequireAuthorization(Policies.Admin);
        users.MapGet("", List);
        users.MapPost("", Create);
        users.MapPut("/{id:int}", Update);
        users.MapPost("/{id:int}/reset-password", ResetPassword);
        users.MapPost("/{id:int}/reset-two-factor", ResetTwoFactor);
    }

    private static async Task<Ok<UserItem[]>> List(AppDb db, Clock clock)
    {
        var now = clock.UtcNow;
        return TypedResults.Ok(await db.Users.AsNoTracking()
            .OrderByDescending(u => u.IsActive).ThenBy(u => u.LastName).ThenBy(u => u.FirstName)
            .Select(u => new UserItem(u.Id, u.FirstName, u.LastName, u.Email, u.Roles.OrderBy(r => r.Role.SortOrder).Select(r => r.RoleCode).ToArray(),
                u.IsActive, u.TwoFactorEnabled, u.LockedUntil > now, u.LastLoginAt))
            .ToArrayAsync());
    }

    private static async Task<Results<Ok<TemporaryPassword>, ProblemHttpResult>> Create(UserInput input, UserManager<User> users, AppDb db)
    {
        if (await UnknownRole(input, db)) return Answers.Invalid("Deze rol kan niet inloggen.");

        var user = new User { Email = input.Email, FirstName = input.FirstName, LastName = input.LastName, MustChangePassword = true };
        user.Roles.AddRange(input.Roles.Distinct().Select(role => new UserRole { RoleCode = role }));
        var password = NewPassword();
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded) return Answers.Invalid(result.Text());

        db.Log(AuditActions.Create, "users", user.Id, details: new { email = user.Email, roles = input.Roles });
        await db.SaveChangesAsync();
        return TypedResults.Ok(new TemporaryPassword(user.Email, password));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Update(int id, UserInput input, UserManager<User> users, AppDb db)
    {
        // One change at a time. Otherwise two admins who take away each other's role at the same moment leave nobody.
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"LOCK TABLE user_roles IN SHARE ROW EXCLUSIVE MODE");

        if (await users.FindByIdAsync(id.ToString()) is not { } user) return Answers.NotFound();
        if (await UnknownRole(input, db)) return Answers.Invalid("Deze rol kan niet inloggen.");

        var staysAdmin = input.IsActive && input.Roles.Contains(RoleCodes.Admin);
        if (!staysAdmin && !await db.Users.AnyAsync(u => u.Id != id && u.IsActive && u.Roles.Any(r => r.RoleCode == RoleCodes.Admin)))
            return Answers.Conflict("Dit is de enige beheerder. Maak eerst iemand anders beheerder.");

        var oldRoles = user.Roles.Select(r => r.RoleCode).Order().ToArray();
        var newRoles = input.Roles.Distinct().Order().ToArray();
        var before = new { user.Email, user.IsActive, Roles = oldRoles };

        user.FirstName = input.FirstName;
        user.LastName = input.LastName;
        user.IsActive = input.IsActive;
        user.Email = input.Email;
        user.Roles.RemoveAll(r => !newRoles.Contains(r.RoleCode));
        user.Roles.AddRange(newRoles.Except(oldRoles).Select(role => new UserRole { UserId = id, RoleCode = role }));

        var result = await users.UpdateAsync(user);
        if (!result.Succeeded) return Answers.Invalid(result.Text());

        // New rights, or an account that was switched off: end the open sessions.
        if (!oldRoles.SequenceEqual(newRoles) || before.IsActive != input.IsActive) await users.UpdateSecurityStampAsync(user);

        db.Log(AuditActions.Update, "users", id, details: new
        {
            email = new[] { before.Email, user.Email }, is_active = new[] { before.IsActive, user.IsActive }, roles = new[] { oldRoles, newRoles },
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<TemporaryPassword>, ProblemHttpResult>> ResetPassword(int id, UserManager<User> users, AppDb db)
    {
        if (await users.FindByIdAsync(id.ToString()) is not { } user) return Answers.NotFound();
        var password = await users.SetTemporaryPasswordAsync(user);
        db.Log(AuditActions.PasswordReset, "users", id);
        await db.SaveChangesAsync();
        return TypedResults.Ok(new TemporaryPassword(user.Email, password));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> ResetTwoFactor(int id, UserManager<User> users, AppDb db)
    {
        if (await users.FindByIdAsync(id.ToString()) is not { } user) return Answers.NotFound();
        db.Log(AuditActions.TwoFactorReset, "users", id);
        await users.ClearTwoFactorAsync(user);
        return TypedResults.NoContent();
    }

    private static async Task<bool> UnknownRole(UserInput input, AppDb db)
    {
        var allowed = await db.Roles.Where(r => r.CanLogIn).Select(r => r.Code).ToListAsync();
        return input.Roles.Except(allowed).Any();
    }

    /// <summary>Sets a new password that has to be changed at the next login, unlocks the account and ends all sessions.</summary>
    public static async Task<string> SetTemporaryPasswordAsync(this UserManager<User> users, User user)
    {
        var password = NewPassword();
        user.PasswordHash = users.PasswordHasher.HashPassword(user, password);
        user.MustChangePassword = true;
        user.FailedLoginCount = 0;
        user.LockedUntil = null;
        await users.UpdateSecurityStampAsync(user);
        return password;
    }

    /// <summary>Such as "k7fm-9xwp-tq3e-h8rd": without characters that look alike, because it is passed on by hand.</summary>
    private static string NewPassword() =>
        string.Join('-', Enumerable.Range(0, 4).Select(_ => RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyz23456789", 4)));
}
