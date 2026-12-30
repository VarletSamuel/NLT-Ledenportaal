using Ledenportaal.Api.Data;
using Ledenportaal.Api.Features;
using Ledenportaal.Api.Security;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ledenportaal.Api;

/// <summary>What happens outside the web pages: the very first account, and a way back in for a locked-out admin.</summary>
public static class Commands
{
    /// <summary>After a restart of the whole server, the database can need a moment longer than the API.</summary>
    public static async Task WaitForDatabaseAsync(IServiceProvider services, ILogger logger)
    {
        var db = services.GetRequiredService<AppDb>();
        for (var attempt = 1; !await db.Database.CanConnectAsync(); attempt++)
        {
            if (attempt == 30) throw new InvalidOperationException("The database can't be reached. Check ConnectionStrings__Database.");
            logger.LogWarning("The database can't be reached yet. Trying again in two seconds.");
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
    }

    /// <summary>
    /// Creates the first admin from Admin__Email and Admin__Password. If that account exists already, it only gets the
    /// role. Does nothing as long as there is an admin.
    /// </summary>
    public static async Task CreateFirstAdminAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
    {
        var db = services.GetRequiredService<AppDb>();
        if (await db.Users.AnyAsync(u => u.Roles.Any(r => r.RoleCode == RoleCodes.Admin))) return;

        var (email, password) = (configuration["Admin:Email"], configuration["Admin:Password"]);
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("There is no admin yet. Set Admin__Email and Admin__Password and restart to create one.");
            return;
        }

        var users = services.GetRequiredService<UserManager<User>>();
        if (await users.FindByEmailAsync(email.Trim()) is { } known)
        {
            known.IsActive = true;
            known.Roles.Add(new() { RoleCode = RoleCodes.Admin });
            await users.UpdateSecurityStampAsync(known);
            logger.LogWarning("There was no admin any more. The account in Admin__Email is one now, with the password it already had.");
            return;
        }

        var admin = new User { Email = email.Trim(), FirstName = "Beheerder", LastName = "NLT", MustChangePassword = true, Roles = [new() { RoleCode = RoleCodes.Admin }] };
        var result = await users.CreateAsync(admin, password);
        if (!result.Succeeded) throw new InvalidOperationException($"The first admin couldn't be created: {result.Text()}");
        logger.LogInformation("The first admin was created. The password has to be changed at the first login.");
    }

    /// <summary>"reset-login name@example.com": a new temporary password, and two-step login is set up again.</summary>
    public static async Task<int> ResetLoginAsync(IServiceProvider services, string email)
    {
        var users = services.GetRequiredService<UserManager<User>>();
        if (await users.FindByEmailAsync(email) is not { } user)
        {
            Console.Error.WriteLine($"There is no account for {email}.");
            return 1;
        }

        user.IsActive = true;
        await users.ClearTwoFactorAsync(user);
        var password = await users.SetTemporaryPasswordAsync(user);
        var db = services.GetRequiredService<AppDb>();
        db.Log(AuditActions.PasswordReset, "users", user.Id, details: new { command = "reset-login" });
        await db.SaveChangesAsync();
        Console.WriteLine($"Temporary password for {user.Email}: {password}");
        return 0;
    }
}
