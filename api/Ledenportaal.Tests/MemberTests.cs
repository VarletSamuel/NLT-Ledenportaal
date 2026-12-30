using System.Net;
using Ledenportaal.Shared;
using Ledenportaal.Tests.Setup;

namespace Ledenportaal.Tests;

/// <summary>Members, parents, seasons, groups and trajectories.</summary>
public sealed class MemberTests(Portal portal) : IClassFixture<Portal>
{
    private static MemberInput NewMember(string firstName) => new() { FirstName = firstName, LastName = "Nieuweling", BirthDate = new(2016, 5, 4), JoinedOn = new(2025, 9, 1) };

    [Fact]
    public async Task A_member_with_a_mistake_isnt_saved()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        var message = await headCoach.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/members",
            new MemberInput { FirstName = " ", LastName = "Fout", BirthDate = new(2016, 5, 4), JoinedOn = new(2015, 1, 1), Email = "geen adres", ConsentDate = new(2025, 1, 1) });
        Assert.Contains("voornaam", message);
        Assert.Contains("geldig e-mailadres", message);

        // The rules that compare fields come after the ones for a single field.
        var second = await headCoach.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/members",
            new MemberInput { FirstName = "Toch", LastName = "Fout", BirthDate = new(2016, 5, 4), JoinedOn = new(2015, 1, 1), ConsentDate = new(2025, 1, 1) });
        Assert.Contains("voor de geboorte", second);
        Assert.Contains("toestemming", second);

        await headCoach.PostAsync<int>("/members", NewMember("Dubbel"));
        var twice = NewMember(" dubbel ");
        Assert.Contains("Er is al een lid", await headCoach.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, "/members", twice));
    }

    [Fact]
    public async Task Brothers_and_sisters_share_a_parent()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        var (first, second) = (await headCoach.PostAsync<int>("/members", NewMember("Broer")), await headCoach.PostAsync<int>("/members", NewMember("Zus")));
        var parent = new GuardianInput { FirstName = "Ouder", LastName = "Nieuweling", Email = "ouder.nieuweling@example.com", RelationCode = "mother" };
        await headCoach.PostAsync($"/members/{first}/guardians", parent);
        parent.Email = "Ouder.Nieuweling@Example.com";
        await headCoach.PostAsync($"/members/{second}/guardians", parent);
        await headCoach.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, $"/members/{second}/guardians", parent);

        var guardian = Assert.Single((await headCoach.DossierAsync(first)).Guardians);
        Assert.Equal(["Zus Nieuweling"], guardian.OtherChildren);

        // A new address for the parent counts for both children.
        parent.Email = "nieuw.adres@example.com";
        await headCoach.PutAsync($"/members/{first}/guardians/{guardian.Id}", parent);
        Assert.Equal("nieuw.adres@example.com", (await headCoach.DossierAsync(second)).Guardians[0].Email);

        await headCoach.DeleteAsync($"/members/{first}/guardians/{guardian.Id}");
        Assert.Single((await headCoach.DossierAsync(second)).Guardians);
        await headCoach.DeleteAsync($"/members/{second}/guardians/{guardian.Id}");
        Assert.Equal("0", await portal.SqlAsync($"SELECT count(*) FROM guardians WHERE id = {guardian.Id}"));
    }

    [Fact]
    public async Task Leaving_the_club_ends_the_groups_but_keeps_the_history()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        var before = await headCoach.DossierAsync("Rune Wisselzone");
        var today = DateOnly.FromDateTime(DateTime.Today);
        await portal.SqlAsync($"""
            INSERT INTO seasons (name, start_date, end_date) VALUES ('Verre toekomst', '2090-09-01', '2091-08-31');
            INSERT INTO group_memberships (member_id, group_id, season_id, start_date) SELECT {before.Id}, 1, id, start_date FROM seasons WHERE name = 'Verre toekomst';
            """);
        MemberInput Leaving(DateOnly on) => new() { FirstName = before.FirstName, LastName = before.LastName, BirthDate = before.BirthDate, JoinedOn = before.JoinedOn, LeftOn = on };

        // A date long ago would throw away groups that really happened.
        await headCoach.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Put, $"/members/{before.Id}", Leaving(before.JoinedOn));
        Assert.Equal(before.Memberships.Length + 1, (await headCoach.DossierAsync(before.Id)).Memberships.Length);

        await headCoach.PutAsync($"/members/{before.Id}", Leaving(today));
        var after = await headCoach.DossierAsync(before.Id);
        Assert.Equal(before.Memberships.Where(m => m.StartDate <= today).Select(m => m.Id), after.Memberships.Select(m => m.Id));  // the whole history, nothing planned
        Assert.Equal(today, after.Memberships[0].EndDate);
        Assert.Equal(before.Memberships.Where(m => m.LastDay < today).Select(m => m.EndDate), after.Memberships.Skip(1).Select(m => m.EndDate));  // earlier seasons stay as they were
        Assert.Equal(before.Tests.Length, after.Tests.Length);
    }

    [Fact]
    public async Task A_new_season_can_copy_the_groups_of_the_previous_one()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        var current = (await headCoach.LookupsAsync()).CurrentSeason!;
        var input = new SeasonInput { Name = "Volgend seizoen", StartDate = current.EndDate.AddDays(-10), EndDate = current.EndDate.AddYears(1), CopyFromSeasonId = current.Id };
        Assert.Contains(current.Name, await headCoach.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, "/seasons", input));

        input.StartDate = current.EndDate.AddDays(1);
        var id = await headCoach.PostAsync<int>("/seasons", input);
        var (old, copy) = (await headCoach.GetAsync<GroupItem[]>($"/groups?seasonId={current.Id}"), await headCoach.GetAsync<GroupItem[]>($"/groups?seasonId={id}"));
        Assert.Equal(old.Select(g => string.Join(",", g.Coaches.Select(c => c.Name))), copy.Select(g => string.Join(",", g.Coaches.Select(c => c.Name))));
        Assert.Equal(old.Sum(g => g.Members.Count(m => m.EndDate is null)), copy.Sum(g => g.Members.Length));
        Assert.All(copy.SelectMany(g => g.Members), m => Assert.Equal(input.StartDate, m.StartDate));

        // The new season hasn't started, so the coaches still see their current groups.
        Assert.Equal(current.Id, (await headCoach.LookupsAsync()).CurrentSeasonId);
    }

    [Fact]
    public async Task Groups_with_history_stay()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        await headCoach.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Delete, $"/groups/{(await headCoach.GroupAsync("Jeugd A")).Id}");
        await headCoach.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, "/groups", new GroupInput { Name = "Jeugd A" });
        var id = await headCoach.PostAsync<int>("/groups", new GroupInput { Name = "Tijdelijk", SortOrder = 9 });
        await headCoach.DeleteAsync($"/groups/{id}");
    }

    [Fact]
    public async Task The_trajectory_keeps_every_decision()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        var member = await headCoach.FindAsync("Noor Duinloper");
        var steps = (await headCoach.DossierAsync(member.Id)).Trajectory.Length;
        await headCoach.PostAsync($"/members/{member.Id}/trajectory", new TrajectoryInput { StageCode = "selection", DecisionCode = "start", Date = DateOnly.FromDateTime(DateTime.Today), Reason = "Klaar voor meer." });

        var dossier = await headCoach.DossierAsync(member.Id);
        Assert.Equal(steps + 1, dossier.Trajectory.Length);
        Assert.Equal(("selection", "Klaar voor meer.", "Tine Stopwatch"), (dossier.Trajectory[0].StageCode, dossier.Trajectory[0].Reason, dossier.Trajectory[0].DecidedBy));
        Assert.Equal("selection", (await headCoach.FindAsync("Noor Duinloper")).StageCode);
    }

    [Fact]
    public async Task Every_change_is_in_the_log_with_the_old_and_new_value()
    {
        var (headCoach, admin) = (await portal.LoginAsync(Portal.HeadCoach), await portal.LoginAsync(Portal.Admin));
        var member = await headCoach.DossierAsync("Seppe Zadelpen");
        await headCoach.PutAsync($"/members/{member.Id}", new MemberInput { FirstName = "Seppe", LastName = "Zadelpen", BirthDate = member.BirthDate, JoinedOn = member.JoinedOn, Gender = "m", Phone = "0470 99 99 99", ConsentDate = member.ConsentDate, ConsentGivenBy = member.ConsentGivenBy });

        var line = (await admin.GetAsync<AuditItem[]>("/audit?action=update")).First(a => a.MemberId == member.Id);
        Assert.Equal(("Tine Stopwatch", "members", "Seppe Zadelpen", """{"phone": [null, "0470 99 99 99"]}"""), (line.UserName, line.Entity, line.MemberName, line.Details));
    }

    [Fact]
    public async Task The_start_page_shows_what_still_needs_work()
    {
        var home = await (await portal.LoginAsync(Portal.HeadCoach)).GetAsync<HomePage>("/home");
        Assert.Contains(home.Attention!.WithoutGroup, m => m.Name == "Bram Bidon");
        Assert.DoesNotContain(home.Attention.WithoutGroup, m => m.Name == "Ann Rustdag");  // has left the club
        Assert.Contains(home.Attention.WithoutConsent, m => m.Name == "Mila Plons");
        Assert.Equal(5, home.Groups.Length);
        Assert.Equal(8, home.RecentTests.Length);
    }
}
