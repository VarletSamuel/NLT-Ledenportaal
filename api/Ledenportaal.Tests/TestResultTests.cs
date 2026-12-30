using System.Net;
using Ledenportaal.Shared;
using Ledenportaal.Tests.Setup;

namespace Ledenportaal.Tests;

/// <summary>The four kinds of tests, and competitions.</summary>
public sealed class TestResultTests(Portal portal) : IClassFixture<Portal>
{
    private static TestSessionInput Session(string type, DateOnly date, int coachId, params TestResultInput[] results) => new()
    {
        TestTypeCode = type, Date = date, Location = "Zwembad", Weather = "Binnen", CoachId = coachId, Results = [.. results],
    };

    public static TestSessionInput Run(int memberId, int coachId) =>
        Session(TestTypeCodes.Run3Km, new(2025, 1, 5), coachId, new TestResultInput { MemberId = memberId, DurationS = 700 });

    private static async Task<int> CoachIdAsync(PortalClient client, string name) => (await client.LookupsAsync()).Coaches.Single(c => c.Name == name).Id;

    [Fact]
    public async Task A_test_day_is_saved_for_the_whole_group_with_all_its_fields()
    {
        var koen = await portal.LoginAsync(Portal.Koen);
        var (lotte, fien) = (await koen.FindAsync("Lotte Golfslag"), await koen.FindAsync("Fien Wielewaal"));
        var coachId = await CoachIdAsync(koen, "Koen Kasseien");
        await koen.PostAsync("/tests", Session(TestTypeCodes.BikeFtp, new(2025, 1, 10), coachId,
            new TestResultInput { MemberId = lotte.Id, FtpWatts = 182, FtpProtocolCode = "other", FtpProtocolNote = "2 x 8 minuten", WeightKg = 51.6m, AverageHeartRate = 178, Notes = "  Sterk gereden  ", DurationS = 1 },
            new TestResultInput { MemberId = fien.Id, FtpWatts = 165, FtpProtocolCode = "ramp", FtpProtocolNote = "hoort hier niet" }));

        var test = (await koen.DossierAsync(lotte.Id)).Tests.Single(t => t.Date == new DateOnly(2025, 1, 10));
        Assert.Equal((182, "other", "2 x 8 minuten", 51.6m, 178, "Sterk gereden"), (test.FtpWatts, test.FtpProtocolCode, test.FtpProtocolNote, test.WeightKg, test.AverageHeartRate, test.Notes));
        Assert.Equal(("Koen Kasseien", "Zwembad", "Binnen"), (test.CoachName, test.Location, test.Weather));
        Assert.Null(test.DurationS);  // belongs to another kind of test
        Assert.Null((await koen.DossierAsync(fien.Id)).Tests.Single(t => t.Date == new DateOnly(2025, 1, 10)).FtpProtocolNote);
    }

    [Fact]
    public async Task One_wrong_result_means_nothing_is_saved()
    {
        var koen = await portal.LoginAsync(Portal.Koen);
        var (lotte, fien) = (await koen.FindAsync("Lotte Golfslag"), await koen.FindAsync("Fien Wielewaal"));
        var coachId = await CoachIdAsync(koen, "Koen Kasseien");
        var date = new DateOnly(2025, 2, 1);
        var good = new TestResultInput { MemberId = lotte.Id, DurationS = 1200, DistanceM = 1000 };

        var message = await koen.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/tests",
            Session(TestTypeCodes.Swim20Min, date, coachId, good, new TestResultInput { MemberId = fien.Id, DurationS = 1200 }));
        Assert.Equal("Fien Wielewaal: vul de afstand in.", message);
        Assert.DoesNotContain((await koen.DossierAsync(lotte.Id)).Tests, t => t.Date == date);

        await koen.PostAsync("/tests", Session(TestTypeCodes.Swim20Min, date, coachId, good));
        Assert.Contains("Lotte Golfslag", await koen.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, "/tests", Session(TestTypeCodes.Swim20Min, date, coachId, good)));
    }

    [Fact]
    public async Task Every_test_needs_a_date_location_coach_and_weather()
    {
        var koen = await portal.LoginAsync(Portal.Koen);
        var member = await koen.FindAsync("Lotte Golfslag");
        var empty = new TestSessionInput { TestTypeCode = TestTypeCodes.Run3Km, Results = [new() { MemberId = member.Id, DurationS = 700 }] };
        var message = await koen.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/tests", empty);
        foreach (var part in new[] { "datum", "locatie", "wie de test afneemt", "weersomstandigheden" }) Assert.Contains(part, message);

        var coachId = await CoachIdAsync(koen, "Koen Kasseien");
        var future = Session(TestTypeCodes.Run3Km, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3), coachId, empty.Results[0]);
        Assert.Contains("toekomst", await koen.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/tests", future));
        var admin = await portal.WithDatabaseAsync(db => Task.FromResult(db.Users.Single(u => u.Email == Portal.Admin).Id));
        Assert.Contains("wie de test afneemt", await koen.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/tests",
            Session(TestTypeCodes.Run3Km, new(2025, 3, 3), admin, empty.Results[0])));
    }

    [Fact]
    public async Task A_lactate_test_keeps_every_step_and_can_be_corrected()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        var member = await headCoach.FindAsync("Arne Tijdrit");
        var coachId = await CoachIdAsync(headCoach, "Tine Stopwatch");
        var date = new DateOnly(2025, 3, 1);
        TestSessionInput Steps(params LactateStepInput[] steps) => Session(TestTypeCodes.RunLactate, date, coachId, new TestResultInput { MemberId = member.Id, Steps = [.. steps] });

        // Entered in any order; kept from slow to fast.
        await headCoach.PostAsync("/tests", Steps(new() { PaceSPerKm = 260, LactateMmol = 4.6m, HeartRate = 181 }, new() { PaceSPerKm = 300, LactateMmol = 1.4m }, new() { PaceSPerKm = 280, LactateMmol = 2.6m, HeartRate = 169 }));
        async Task<TestItem> SavedAsync() => (await headCoach.DossierAsync(member.Id)).Tests.Single(t => t.Date == date);
        var test = await SavedAsync();
        Assert.Equal([new(300, 1.4m, null), new(280, 2.6m, 169), new(260, 4.6m, 181)], test.Steps);

        await headCoach.PutAsync($"/tests/{test.Id}", Steps(new() { PaceSPerKm = 300, LactateMmol = 1.5m }, new() { PaceSPerKm = 270, LactateMmol = 3.9m, HeartRate = 175 }));
        Assert.Equal([new(300, 1.5m, null), new(270, 3.9m, 175)], (await SavedAsync()).Steps);
        Assert.Contains("4,6 mmol/l", await portal.SqlAsync($"SELECT details FROM audit_log WHERE entity = 'tests' AND entity_id = {test.Id} AND action = 'update'"));

        Assert.Contains("minstens twee stappen", await headCoach.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Put, $"/tests/{test.Id}", Steps(new LactateStepInput { PaceSPerKm = 300, LactateMmol = 1 })));
        await headCoach.DeleteAsync($"/tests/{test.Id}");
        Assert.DoesNotContain((await headCoach.DossierAsync(member.Id)).Tests, t => t.Id == test.Id);
    }

    [Fact]
    public async Task Competition_results_with_split_times()
    {
        var (headCoach, koen) = (await portal.LoginAsync(Portal.HeadCoach), await portal.LoginAsync(Portal.Koen));
        var member = await koen.FindAsync("Jasper Trapper");
        var input = new CompetitionInput { Name = "Testtriatlon", Date = new(2025, 6, 1), Location = "Proefdorp", SportCode = "triathlon" };
        var id = await koen.PostAsync<int>("/competitions", input);
        await koen.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, "/competitions", input);

        var result = new ResultInput { MemberId = member.Id, Event = "1/8 triatlon", TotalS = 3600, SwimS = 600, T1S = 60, BikeS = 1900, T2S = 40, RunS = 1000, OverallRank = 12, CategoryRank = 3, Category = "Jeugd B" };
        await koen.PostAsync($"/competitions/{id}/results", result);
        Assert.Contains("al een resultaat", await koen.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, $"/competitions/{id}/results", result));

        var saved = Assert.Single((await koen.GetAsync<CompetitionDetail>($"/competitions/{id}")).Results);
        Assert.Equal((3600m, 600m, 60m, 1900m, 40m, 1000m, 12, 3), (saved.TotalS, saved.SwimS, saved.T1S, saved.BikeS, saved.T2S, saved.RunS, saved.OverallRank, saved.CategoryRank));

        result.TotalS = 3000;
        Assert.Contains("tussentijden", await headCoach.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Put, $"/results/{saved.Id}", result));
        await headCoach.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Put, $"/results/{saved.Id}", new ResultInput { MemberId = member.Id });
        await headCoach.PutAsync($"/results/{saved.Id}", new ResultInput { MemberId = member.Id, Event = "1/8 triatlon", Status = ResultStatus.DidNotFinish });

        await headCoach.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Delete, $"/competitions/{id}");
        await headCoach.DeleteAsync($"/results/{saved.Id}");
        await headCoach.DeleteAsync($"/competitions/{id}");
    }
}
