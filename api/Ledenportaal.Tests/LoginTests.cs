using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Ledenportaal.Api;
using Ledenportaal.Shared;
using Ledenportaal.Tests.Setup;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ledenportaal.Tests;

public sealed class StrictPortal(Database database) : Portal(database)
{
    protected override Dictionary<string, string> Settings => new() { ["Security:RequireTwoFactor"] = "true" };
}

public sealed class LoginTests(StrictPortal portal) : IClassFixture<StrictPortal>
{
    private static LoginInput With(string email, string password = Portal.Password) => new() { Email = email, Password = password };

    [Fact]
    public async Task A_wrong_password_and_an_unknown_address_look_the_same()
    {
        var client = portal.NewClient();
        var wrong = await client.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/auth/login", With(Portal.Sara, "niet-het-wachtwoord"));
        var unknown = await client.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/auth/login", With("niemand@example.com"));
        Assert.Equal(wrong, unknown);
        Assert.Empty(await client.BytesAsync(HttpMethod.Get, "/auth/me"));
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_for_a_while()
    {
        var client = portal.NewClient();
        Task<string> TryAsync(string email, string password) => client.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/auth/login", With(email, password));
        var messages = new List<string>();
        for (var i = 0; i < 5; i++) messages.Add(await TryAsync(Portal.Els, "fout-wachtwoord"));
        messages.Add(await TryAsync(Portal.Els, Portal.Password));  // now the right one is refused too
        Assert.Contains("kwartier", messages[0]);

        // Nothing shows that this address has an account, or that the last password was right.
        for (var i = 0; i < 6; i++) messages.Add(await TryAsync("niemand@example.com", "fout-wachtwoord"));
        Assert.Single(messages.Distinct());

        await portal.SqlAsync("UPDATE users SET locked_until = now() - interval '1 second' WHERE email = 'els@example.com'");
        await portal.LoginAsync(Portal.Els);
    }

    [Fact]
    public async Task The_head_coach_logs_in_in_two_steps()
    {
        var client = portal.NewClient();
        Assert.Equal(LoginStep.TwoFactorSetup, (await client.PostAsync<LoginResult>("/auth/login", With(Portal.HeadCoach))).Step);
        await client.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Get, "/members");  // the password alone isn't enough

        var setup = await client.PostAsync<TwoFactorSetup>("/auth/two-factor/setup");
        Assert.StartsWith("<svg", setup.QrCodeSvg);
        await client.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/auth/two-factor/confirm", new CodeInput { Code = "000000" });
        var codes = (await client.PostAsync<RecoveryCodes>("/auth/two-factor/confirm", new CodeInput { Code = Totp(setup.Key) })).Codes;
        Assert.Equal(10, codes.Distinct().Count());
        Assert.NotEmpty(await client.GetAsync<MemberListItem[]>("/members"));

        // Next time: password, then a code. Setting it up again with only a password isn't possible.
        var second = portal.NewClient();
        Assert.Equal(LoginStep.TwoFactorCode, (await second.PostAsync<LoginResult>("/auth/login", With(Portal.HeadCoach))).Step);
        await second.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/auth/two-factor/setup");
        await second.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Get, "/members");
        await second.PostAsync<LoginResult>("/auth/two-factor", new CodeInput { Code = Totp(setup.Key), RememberDevice = true });
        Assert.NotEmpty(await second.GetAsync<MemberListItem[]>("/members"));

        // The same device is remembered.
        await second.PostAsync("/auth/logout");
        Assert.Equal(LoginStep.Done, (await second.PostAsync<LoginResult>("/auth/login", With(Portal.HeadCoach))).Step);

        // Without the phone: a recovery code, that works once. How it is typed doesn't matter.
        var third = portal.NewClient();
        await third.PostAsync<LoginResult>("/auth/login", With(Portal.HeadCoach));
        await third.PostAsync<LoginResult>("/auth/recovery-code", new CodeInput { Code = codes[0].ToLowerInvariant().Replace("-", "") });
        Assert.Equal(9, (await third.GetAsync<Me>("/auth/me")).RecoveryCodesLeft);
        var fourth = portal.NewClient();
        await fourth.PostAsync<LoginResult>("/auth/login", With(Portal.HeadCoach));
        await fourth.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/auth/recovery-code", new CodeInput { Code = codes[0] });
    }

    [Fact]
    public async Task Someone_else_with_the_same_password_doesnt_see_the_secret_of_the_phone()
    {
        var (owner, other) = (portal.NewClient(), portal.NewClient());
        foreach (var client in new[] { owner, other })
            Assert.Equal(LoginStep.TwoFactorSetup, (await client.PostAsync<LoginResult>("/auth/login", With(Portal.Admin))).Step);

        var otherKey = (await other.PostAsync<TwoFactorSetup>("/auth/two-factor/setup")).Key;
        var key = (await owner.PostAsync<TwoFactorSetup>("/auth/two-factor/setup")).Key;
        Assert.NotEqual(otherKey, key);
        Assert.Equal(key, (await owner.PostAsync<TwoFactorSetup>("/auth/two-factor/setup")).Key);  // the QR code stays the same when the page reloads

        await owner.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/auth/two-factor/confirm", new CodeInput { Code = Totp(otherKey) });
        await owner.PostAsync<RecoveryCodes>("/auth/two-factor/confirm", new CodeInput { Code = Totp(key) });

        // From now on only the phone of the owner counts.
        await other.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/auth/two-factor/confirm", new CodeInput { Code = Totp(otherKey) });
        await other.PostAsync<LoginResult>("/auth/login", With(Portal.Admin));
        await other.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/auth/two-factor", new CodeInput { Code = Totp(otherKey) });
        await other.PostAsync<LoginResult>("/auth/two-factor", new CodeInput { Code = Totp(key) });
    }

    [Fact]
    public async Task Someone_with_a_temporary_password_first_has_to_change_it()
    {
        // The admin of this portal needs two steps, so a new account is made with SQL here.
        var client = portal.NewClient();
        await portal.SqlAsync("UPDATE users SET must_change_password = true WHERE email = 'koen@example.com'");
        Assert.Equal(LoginStep.Done, (await client.PostAsync<LoginResult>("/auth/login", With(Portal.Koen))).Step);
        Assert.True((await client.GetAsync<Me>("/auth/me")).MustChangePassword);
        await client.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Get, "/members");

        ChangePasswordInput To(string password) => new() { CurrentPassword = Portal.Password, NewPassword = password, RepeatPassword = password };
        await client.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/auth/password", To("kort"));
        await client.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/auth/password", To("aaaaaaaaaaaaaaa"));
        await client.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/auth/password", To(Portal.Password));
        await client.PostAsync("/auth/password", To("een nieuw wachtwoord"));

        Assert.NotEmpty(await client.GetAsync<MemberListItem[]>("/members"));
        await portal.NewClient().RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/auth/login", With(Portal.Koen));
        await portal.LoginAsync(Portal.Koen, "een nieuw wachtwoord");
    }

    [Fact]
    public async Task A_request_without_the_header_of_the_app_is_refused()
    {
        var response = await portal.CreateClient().PostAsJsonAsync("/api/auth/login", With(Portal.Sara));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    /// <summary>What an authenticator app on a phone does (RFC 6238).</summary>
    private static string Totp(string key)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = string.Concat(key.Replace(" ", "").ToUpperInvariant().Select(c => Convert.ToString(alphabet.IndexOf(c), 2).PadLeft(5, '0')));
        var secret = bits.Chunk(8).Where(b => b.Length == 8).Select(b => Convert.ToByte(new string(b), 2)).ToArray();
        var step = BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30).Reverse().ToArray();
        var hash = HMACSHA1.HashData(secret, step);
        var offset = hash[^1] & 0xf;
        var number = ((hash[offset] & 0x7f) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (number % 1_000_000).ToString("000000");
    }
}

/// <summary>The settings for the NAS: HTTPS only, and few login attempts.</summary>
public sealed class NasPortal(Database database) : Portal(database)
{
    protected override Dictionary<string, string> Settings => new() { ["Security:Https"] = "true", ["Security:LoginAttempts"] = "3" };
}

public sealed class NasLoginTests(NasPortal portal) : IClassFixture<NasPortal>
{
    [Fact]
    public async Task The_session_cookie_is_locked_down_and_attempts_are_limited()
    {
        var client = portal.CreateClient(new() { BaseAddress = new("https://localhost") });
        client.DefaultRequestHeaders.Add(ApiHeaders.Csrf, "1");
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginInput { Email = Portal.Sara, Password = Portal.Password });
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("__Host-ledenportaal="));
        Assert.Contains("secure", cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=strict", cookie);
        Assert.Contains("path=/", cookie);
        Assert.True(response.Headers.CacheControl?.NoStore);

        for (var i = 0; i < 2; i++) await client.PostAsJsonAsync("/api/auth/login", new LoginInput { Email = "a@example.com", Password = "x" });
        var tooMany = await client.PostAsJsonAsync("/api/auth/login", new LoginInput { Email = "a@example.com", Password = "x" });
        Assert.Equal(HttpStatusCode.TooManyRequests, tooMany.StatusCode);
        Assert.Contains("Te veel pogingen", await tooMany.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/members")).StatusCode);  // the rest goes on
    }
}

/// <summary>A new installation: no members, no accounts.</summary>
public sealed class NewPortal(Database database) : Portal(database)
{
    protected override bool EmptyDatabase => true;
    protected override Dictionary<string, string> Settings => new() { ["Admin:Email"] = "eerste@example.com", ["Admin:Password"] = "eerste-wachtwoord" };
}

public sealed class NewPortalTests(NewPortal portal) : IClassFixture<NewPortal>
{
    [Fact]
    public async Task The_first_admin_can_start_from_nothing()
    {
        var admin = await portal.LoginAsync("eerste@example.com", "eerste-wachtwoord");
        Assert.True((await admin.GetAsync<Me>("/auth/me")).MustChangePassword);
        await admin.PostAsync("/auth/password", new ChangePasswordInput { CurrentPassword = "eerste-wachtwoord", NewPassword = "mijn eigen wachtwoord", RepeatPassword = "mijn eigen wachtwoord" });

        // Every page works without any data.
        Assert.Empty(await admin.GetAsync<MemberListItem[]>("/members"));
        Assert.Null((await admin.LookupsAsync()).CurrentSeasonId);
        Assert.Empty((await admin.GetAsync<HomePage>("/home")).Groups);
        Assert.Empty(await admin.GetAsync<CompetitionItem[]>("/competitions"));

        // A coach gets a temporary password that works once.
        var coach = await admin.PostAsync<TemporaryPassword>("/users", new UserInput { FirstName = "Nieuwe", LastName = "Trainer", Email = "Trainer@Example.com", Roles = [RoleCodes.Coach] });
        Assert.True((await (await portal.LoginAsync("trainer@example.com", coach.Password)).GetAsync<Me>("/auth/me")).MustChangePassword);
        await admin.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/users", new UserInput { FirstName = "Dubbel", LastName = "Adres", Email = "trainer@example.com", Roles = [RoleCodes.Coach] });
    }
}

public sealed class AccountTests(Portal portal) : IClassFixture<Portal>
{
    private static async Task<UserItem> UserAsync(PortalClient admin, string email) => (await admin.GetAsync<UserItem[]>("/users")).Single(u => u.Email == email);
    private static UserInput Input(UserItem user) => new() { FirstName = user.FirstName, LastName = user.LastName, Email = user.Email, Roles = [.. user.Roles], IsActive = user.IsActive };

    [Fact]
    public async Task The_last_admin_cant_be_removed()
    {
        var admin = await portal.LoginAsync(Portal.Admin);
        var self = await UserAsync(admin, Portal.Admin);
        var withoutRole = Input(self);
        withoutRole.Roles = [RoleCodes.Coach];
        await admin.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Put, $"/users/{self.Id}", withoutRole);
        var inactive = Input(self);
        inactive.IsActive = false;
        await admin.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Put, $"/users/{self.Id}", inactive);
    }

    [Fact]
    public async Task Two_admins_who_remove_each_other_at_the_same_moment_cant_both_succeed()
    {
        var admin = await portal.LoginAsync(Portal.Admin);
        var temporary = await admin.PostAsync<TemporaryPassword>("/users", new UserInput { FirstName = "Tweede", LastName = "Beheerder", Email = "tweede@example.com", Roles = [RoleCodes.Admin] });
        var second = await portal.LoginAsync(temporary.Email, temporary.Password);
        await second.PostAsync("/auth/password", new ChangePasswordInput { CurrentPassword = temporary.Password, NewPassword = "een eigen wachtwoord", RepeatPassword = "een eigen wachtwoord" });
        try
        {
            async Task<HttpResponseMessage> RemoveRoleAsync(PortalClient client, UserItem user)
            {
                var input = Input(user);
                input.Roles = [RoleCodes.Coach];
                return await client.SendAsync(HttpMethod.Put, $"/users/{user.Id}", input);
            }
            var (one, two) = (await UserAsync(admin, Portal.Admin), await UserAsync(admin, temporary.Email));
            var answers = await Task.WhenAll(RemoveRoleAsync(admin, two), RemoveRoleAsync(second, one));
            Assert.Single(answers, a => a.IsSuccessStatusCode);
            Assert.Equal("1", await portal.SqlAsync("SELECT count(*) FROM user_roles WHERE role_code = 'admin'"));
        }
        finally
        {
            await portal.SqlAsync($"DELETE FROM user_roles WHERE role_code = 'admin'; INSERT INTO user_roles (user_id, role_code) SELECT id, 'admin' FROM users WHERE email = '{Portal.Admin}'");
        }
    }

    [Fact]
    public async Task When_no_admin_is_left_a_restart_brings_one_back()
    {
        await portal.SqlAsync("DELETE FROM user_roles WHERE role_code = 'admin'");
        var settings = new ConfigurationBuilder().AddInMemoryCollection([new("Admin:Email", Portal.Admin), new("Admin:Password", "niet meer van toepassing")]).Build();
        await using (var scope = portal.Services.CreateAsyncScope()) await Commands.CreateFirstAdminAsync(scope.ServiceProvider, settings, NullLogger.Instance);
        Assert.NotEmpty(await (await portal.LoginAsync(Portal.Admin)).GetAsync<UserItem[]>("/users"));  // with the password from before
    }

    [Fact]
    public async Task Switching_off_an_account_ends_its_sessions()
    {
        var (admin, els) = (await portal.LoginAsync(Portal.Admin), await portal.LoginAsync(Portal.Els));
        await els.GetAsync<MemberListItem[]>("/members");

        var user = await UserAsync(admin, Portal.Els);
        var input = Input(user);
        input.IsActive = false;
        await admin.PutAsync($"/users/{user.Id}", input);
        await els.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Get, "/members");
        await portal.NewClient().RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/auth/login", new LoginInput { Email = Portal.Els, Password = Portal.Password });
    }

    [Fact]
    public async Task A_new_password_from_the_admin_replaces_the_old_one()
    {
        var (admin, sara) = (await portal.LoginAsync(Portal.Admin), await portal.LoginAsync(Portal.Sara));
        var user = await UserAsync(admin, Portal.Sara);
        var temporary = await admin.PostAsync<TemporaryPassword>($"/users/{user.Id}/reset-password");
        await sara.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Get, "/members");
        await portal.NewClient().RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/auth/login", new LoginInput { Email = Portal.Sara, Password = Portal.Password });
        await portal.LoginAsync(Portal.Sara, temporary.Password);
    }

    [Fact]
    public async Task The_reset_login_command_lets_a_locked_out_admin_back_in()
    {
        await portal.SqlAsync("UPDATE users SET locked_until = now() + interval '1 hour', two_factor_enabled = true, authenticator_key = 'ABC' WHERE email = 'koen@example.com'");
        var output = new StringWriter();
        var console = Console.Out;
        Console.SetOut(output);
        try
        {
            await using var scope = portal.Services.CreateAsyncScope();
            Assert.Equal(0, await Commands.ResetLoginAsync(scope.ServiceProvider, Portal.Koen));
        }
        finally
        {
            Console.SetOut(console);
        }
        await portal.LoginAsync(Portal.Koen, output.ToString().Trim().Split(": ")[1]);
    }
}
