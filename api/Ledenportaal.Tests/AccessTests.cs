using System.Net;
using System.Text.RegularExpressions;
using Ledenportaal.Shared;
using Ledenportaal.Tests.Setup;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Ledenportaal.Tests;

/// <summary>Who sees what, and who may change what. The first tests go through every endpoint, also ones added later.</summary>
public sealed partial class AccessTests(Portal portal) : IClassFixture<Portal>
{
    /// <summary>All a coach may do, apart from their own account. Everything else is for the head coach and admins.</summary>
    private static readonly string[] ForCoaches =
    [
        "GET /api/lookups", "GET /api/home", "GET /api/members", "GET /api/members/{memberId}",
        "GET /api/tests", "POST /api/tests", "POST /api/members/{memberId}/feedback",
        "GET /api/competitions", "GET /api/competitions/{id}", "POST /api/competitions", "POST /api/competitions/{id}/results",
        // Only their own entries, see below.
        "PUT /api/tests/{id}", "PUT /api/results/{id}", "PUT /api/competitions/{id}", "PUT /api/feedback/{id}",
        "POST /api/auth/password", "POST /api/auth/recovery-codes", "POST /api/auth/new-phone",
    ];

    private static readonly string[] ForAdminsOnly =
    [
        "GET /api/users", "POST /api/users", "PUT /api/users/{id}", "POST /api/users/{id}/reset-password", "POST /api/users/{id}/reset-two-factor", "GET /api/audit",
    ];

    private static readonly string[] WithoutLogin =
    [
        "GET /api/health", "GET /api/auth/me", "POST /api/auth/logout", "POST /api/auth/login", "POST /api/auth/two-factor",
        "POST /api/auth/two-factor/setup", "POST /api/auth/two-factor/confirm", "POST /api/auth/recovery-code",
    ];

    private IEnumerable<(string Name, bool Anonymous)> Endpoints() =>
        from endpoint in portal.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
        from method in endpoint.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods
        select ($"{method} {TypeInRoute().Replace(endpoint.RoutePattern.RawText!, "").TrimEnd('/')}", endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null);

    [GeneratedRegex(":int")] private static partial Regex TypeInRoute();
    [GeneratedRegex(@"\{\w+\}")] private static partial Regex Parameter();

    private static async Task<HttpStatusCode> TryAsync(PortalClient client, string endpoint)
    {
        var (method, path) = (endpoint.Split(' ')[0], Parameter().Replace(endpoint.Split(' ')[1], "1")["/api".Length..]);
        return (await client.SendAsync(new HttpMethod(method), path, method == "GET" ? null : new { })).StatusCode;
    }

    [Fact]
    public async Task Without_logging_in_nothing_works_except_logging_in()
    {
        var client = portal.NewClient();
        Assert.Equal(WithoutLogin.Order(), Endpoints().Where(e => e.Anonymous).Select(e => e.Name).Order());
        foreach (var (name, _) in Endpoints().Where(e => !e.Anonymous))
            Assert.Equal((name, HttpStatusCode.Unauthorized), (name, await TryAsync(client, name)));
    }

    [Fact]
    public async Task A_coach_can_look_and_add_but_not_manage_or_delete()
    {
        var coach = await portal.LoginAsync(Portal.Koen);
        var others = Endpoints().Select(e => e.Name).Except(ForCoaches).Except(WithoutLogin).ToList();
        Assert.True(others.Count > 30);
        foreach (var name in others)
            Assert.Equal((name, HttpStatusCode.Forbidden), (name, await TryAsync(coach, name)));
        foreach (var name in ForCoaches.Where(n => n.StartsWith("GET")))
            Assert.NotEqual((name, HttpStatusCode.Forbidden), (name, await TryAsync(coach, name)));
    }

    [Fact]
    public async Task Accounts_and_the_log_are_for_admins_only()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        foreach (var name in ForAdminsOnly)
            Assert.Equal((name, HttpStatusCode.Forbidden), (name, await TryAsync(headCoach, name)));

        var admin = await portal.LoginAsync(Portal.Admin);
        Assert.Contains(await admin.GetAsync<UserItem[]>("/users"), u => u is { Email: Portal.Sara, Roles: [RoleCodes.Coach] });
        Assert.NotEmpty(await admin.GetAsync<AuditItem[]>("/audit"));
    }

    [Fact]
    public async Task A_coach_only_sees_members_of_their_own_groups()
    {
        var (headCoach, els) = (await portal.LoginAsync(Portal.HeadCoach), await portal.LoginAsync(Portal.Els));
        var everyone = await headCoach.GetAsync<MemberListItem[]>("/members");
        var ofEls = await els.GetAsync<MemberListItem[]>("/members");

        Assert.Equal(22, everyone.Length);
        Assert.Equal(everyone.Where(m => m.Groups.Any(g => g.Name is "Watergewenning" or "Jeugd A")).Select(m => m.Id).Order(), ofEls.Select(m => m.Id).Order());

        var stranger = everyone.Single(m => m.Name == "Lotte Golfslag").Id;
        await els.RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/members/{stranger}");
        await els.RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Post, $"/members/{stranger}/feedback",
            new FeedbackInput { Date = new(2026, 1, 1), Body = "Dit mag niet." });
        await els.RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Post, "/tests", TestResultTests.Run(stranger, coachId: 3));

        var competition = (await headCoach.GetAsync<CompetitionItem[]>("/competitions"))[0];
        await els.RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Post, $"/competitions/{competition.Id}/results", new ResultInput { MemberId = stranger, TotalS = 900 });
    }

    [Fact]
    public async Task Lists_never_show_members_a_coach_has_no_access_to()
    {
        var sara = await portal.LoginAsync(Portal.Sara);
        var allowed = (await sara.GetAsync<MemberListItem[]>("/members")).Select(m => m.Id).ToHashSet();

        var tests = await sara.GetAsync<TestItem[]>("/tests?from=2000-01-01&to=2100-01-01");
        Assert.NotEmpty(tests);
        Assert.All(tests, t => Assert.Contains(t.MemberId, allowed));
        Assert.All((await sara.GetAsync<HomePage>("/home")).RecentTests, t => Assert.Contains(t.MemberId, allowed));

        foreach (var competition in await sara.GetAsync<CompetitionItem[]>("/competitions"))
        {
            var results = (await sara.GetAsync<CompetitionDetail>($"/competitions/{competition.Id}")).Results;
            Assert.Equal(competition.ResultCount, results.Length);
            Assert.All(results, r => Assert.Contains(r.MemberId, allowed));
        }

        Assert.Equal(["Jeugd A", "Jeugd B"], (await sara.LookupsAsync()).Groups.Select(g => g.Name));
        Assert.Null((await sara.GetAsync<HomePage>("/home")).Attention);
    }

    [Fact]
    public async Task Feedback_follows_its_visibility()
    {
        var (headCoach, koen) = (await portal.LoginAsync(Portal.HeadCoach), await portal.LoginAsync(Portal.Koen));
        var all = (await headCoach.DossierAsync("Lotte Golfslag")).Feedback;
        var forKoen = (await koen.DossierAsync("Lotte Golfslag")).Feedback;

        Assert.Contains(all, f => f.Body.Contains("provinciale team"));
        Assert.DoesNotContain(forKoen, f => f.Body.Contains("provinciale team"));
        Assert.Equal(all.Length - 1, forKoen.Length);

        // Someone always sees what they wrote themselves.
        await koen.PostAsync($"/members/{(await koen.FindAsync("Fien Wielewaal")).Id}/feedback",
            new FeedbackInput { Date = new(2026, 2, 1), Visibility = FeedbackVisibility.HeadCoach, Body = "Alleen voor de hoofdtrainer." });
        Assert.Contains((await koen.DossierAsync("Fien Wielewaal")).Feedback, f => f.Body == "Alleen voor de hoofdtrainer.");
    }

    [Fact]
    public async Task A_coach_corrects_their_own_entries_for_24_hours()
    {
        var (headCoach, koen, sara) = (await portal.LoginAsync(Portal.HeadCoach), await portal.LoginAsync(Portal.Koen), await portal.LoginAsync(Portal.Sara));
        var member = await koen.DossierAsync("Noor Duinloper");  // in a group of both coaches
        Assert.All(member.Tests, t => Assert.False(t.CanEdit));

        // One entry of every kind.
        var test = TestResultTests.Run(member.Id, (await koen.LookupsAsync()).Coaches.Single(c => c.Name == "Koen Kasseien").Id);
        var competition = new CompetitionInput { Name = "Clubloop", Date = new(2025, 1, 5), Location = "Avelgem", SportCode = "run" };
        var result = new ResultInput { MemberId = member.Id, TotalS = 900 };
        var feedback = new FeedbackInput { Date = new(2025, 1, 5), Visibility = FeedbackVisibility.Shared, Body = "Eerste versie." };
        await koen.PostAsync("/tests", test);
        var competitionId = await koen.PostAsync<int>("/competitions", competition);
        await koen.PostAsync($"/competitions/{competitionId}/results", result);
        await koen.PostAsync($"/members/{member.Id}/feedback", feedback);

        var dossier = await koen.DossierAsync(member.Id);
        var note = dossier.Feedback.Single(f => f.Body == "Eerste versie.");
        var entries = new (string Path, object Input)[]
        {
            ($"/tests/{dossier.Tests.Single(t => t.CanEdit).Id}", test), ($"/results/{dossier.Results.Single(r => r.CanEdit).Id}", result),
            ($"/competitions/{competitionId}", competition), ($"/feedback/{note.Id}", feedback),
        };
        Assert.True(note.CanEdit);
        Assert.True((await koen.GetAsync<CompetitionDetail>($"/competitions/{competitionId}")).Competition.CanEdit);
        Assert.False((await sara.GetAsync<CompetitionDetail>($"/competitions/{competitionId}")).Competition.CanEdit);

        test.Results[0].DurationS = 690;
        foreach (var (path, input) in entries)
        {
            await koen.PutAsync(path, input);
            await koen.PutAsync(path, input);  // more than once
            await sara.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Put, path, input);
            await koen.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Delete, path);
        }
        Assert.Equal(690, (await koen.DossierAsync(member.Id)).Tests.Single(t => t.CanEdit).DurationS);

        // What the head coach changed, stays that way.
        feedback.Visibility = FeedbackVisibility.HeadCoach;
        await headCoach.PutAsync(entries[3].Path, feedback);
        feedback.Visibility = FeedbackVisibility.Shared;
        await koen.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Put, entries[3].Path, feedback);
        Assert.False((await koen.DossierAsync(member.Id)).Feedback.Single(f => f.Id == note.Id).CanEdit);

        // A day later only the head coach can.
        await portal.SqlAsync("UPDATE audit_log SET occurred_at = occurred_at - interval '23 hours 55 minutes' WHERE action = 'create'");
        await koen.PutAsync(entries[0].Path, test);
        await portal.SqlAsync("UPDATE audit_log SET occurred_at = occurred_at - interval '10 minutes' WHERE action = 'create'");
        foreach (var (path, input) in entries)
        {
            Assert.Contains("24 uur", await koen.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Put, path, input));
            await headCoach.PutAsync(path, input);
        }
        Assert.All((await koen.DossierAsync(member.Id)).Tests, t => Assert.False(t.CanEdit));
    }

    [Fact]
    public async Task A_coach_cant_change_anything_of_a_member_they_dont_see()
    {
        var (koen, els) = (await portal.LoginAsync(Portal.Koen), await portal.LoginAsync(Portal.Els));
        var member = await koen.FindAsync("Fien Wielewaal");
        var input = new FeedbackInput { Date = new(2025, 1, 6), Body = "Van een ander." };
        await koen.PostAsync($"/members/{member.Id}/feedback", input);
        var note = (await koen.DossierAsync(member.Id)).Feedback.Single(f => f.Body == input.Body);
        await els.RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Put, $"/feedback/{note.Id}", input);
    }

    [Fact]
    public async Task Access_moves_along_when_a_member_changes_group()
    {
        var (headCoach, els, koen) = (await portal.LoginAsync(Portal.HeadCoach), await portal.LoginAsync(Portal.Els), await portal.LoginAsync(Portal.Koen));
        var member = await els.FindAsync("Milan Kettingblad");
        await koen.RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/members/{member.Id}");

        var lookups = await headCoach.LookupsAsync();
        await headCoach.PostAsync($"/groups/{(await headCoach.GroupAsync("Jeugd B")).Id}/members", new GroupMembersInput
        {
            SeasonId = lookups.CurrentSeasonId!.Value, StartDate = DateOnly.FromDateTime(DateTime.Today), MemberIds = [member.Id], EndOtherGroups = true,
        });

        await els.RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/members/{member.Id}");
        var dossier = await koen.DossierAsync(member.Id);
        Assert.Contains(dossier.Memberships, m => m.GroupName == "Jeugd A" && m.EndDate == DateOnly.FromDateTime(DateTime.Today).AddDays(-1));
    }

    [Fact]
    public async Task A_coach_doesnt_see_reports_or_brothers_and_sisters()
    {
        var (headCoach, koen) = (await portal.LoginAsync(Portal.HeadCoach), await portal.LoginAsync(Portal.Koen));
        var member = await headCoach.FindAsync("Lotte Golfslag");
        await headCoach.PostAsync<PreparedReport>($"/members/{member.Id}/reports", new ReportInput { PeriodStart = new(2025, 9, 1), PeriodEnd = new(2026, 8, 31) });

        Assert.Single((await headCoach.DossierAsync(member.Id)).Reports);
        Assert.Contains("Wout Golfslag", (await headCoach.DossierAsync(member.Id)).Guardians[0].OtherChildren);
        Assert.Empty((await koen.DossierAsync(member.Id)).Reports);
        Assert.All((await koen.DossierAsync(member.Id)).Guardians, g => Assert.Empty(g.OtherChildren));
    }

    [Fact]
    public async Task Members_and_parents_cant_log_in_yet()
    {
        await portal.SqlAsync("""
            INSERT INTO users (email, normalized_email, first_name, last_name, password_hash, security_stamp, must_change_password)
            SELECT 'ouder@example.com', 'OUDER@EXAMPLE.COM', 'An', 'Golfslag', password_hash, 'x', false FROM users LIMIT 1;
            INSERT INTO user_roles SELECT id, 'parent' FROM users WHERE email = 'ouder@example.com';
            """);
        await portal.NewClient().RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/auth/login", new LoginInput { Email = "ouder@example.com", Password = Portal.Password });

        var admin = await portal.LoginAsync(Portal.Admin);
        await admin.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/users",
            new UserInput { FirstName = "Een", LastName = "Ouder", Email = "ouder2@example.com", Roles = [RoleCodes.Parent] });
    }
}
