using System.Net;
using Ledenportaal.Shared;
using Ledenportaal.Tests.Setup;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Ledenportaal.Tests;

/// <summary>A report leaves the club, so what is in it matters most.</summary>
public sealed class ReportTests(Portal portal) : IClassFixture<Portal>
{
    private static string Text(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return string.Join("\n", document.GetPages().Select(p => ContentOrderTextExtractor.GetText(p)));
    }

    private static async Task<ReportInput> ThisSeasonAsync(PortalClient client)
    {
        var season = (await client.LookupsAsync()).CurrentSeason!;
        return new() { PeriodStart = season.StartDate, PeriodEnd = season.EndDate };
    }

    [Fact]
    public async Task A_report_never_contains_internal_feedback_or_reasons()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        var member = await headCoach.FindAsync("Lotte Golfslag");
        var input = await ThisSeasonAsync(headCoach);
        input.PeriodStart = new(2010, 1, 1);  // everything
        input.Message = "Een persoonlijk woordje.";
        var text = Text(await headCoach.BytesAsync(HttpMethod.Post, $"/members/{member.Id}/reports/preview", input));

        foreach (var expected in new[] { "Lotte Golfslag", "Een persoonlijk woordje.", "keerpunten gaan een stuk vlotter", "Zwemtest 20 minuten", "FTP-test fietsen", "Looptest 3 km", "Lactaattest lopen", "Jeugdtriatlon Voorbeeldstad", "Selectie" })
            Assert.Contains(expected, text.Replace("\n", " ").Replace("\r", ""));
        foreach (var secret in new[] { "genoeg rust", "provinciale", "ouders bespreken", "richttijden", "zonder stoppen", "5 blokken" })
            Assert.DoesNotContain(secret, text);
    }

    [Fact]
    public async Task The_head_coach_chooses_what_goes_in()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        var member = await headCoach.FindAsync("Lotte Golfslag");
        var input = await ThisSeasonAsync(headCoach);
        (input.IncludeTests, input.IncludeCompetitions, input.IncludeTrajectory, input.IncludeFeedback) = (false, false, false, false);
        var text = Text(await headCoach.BytesAsync(HttpMethod.Post, $"/members/{member.Id}/reports/preview", input));
        Assert.Contains("Lotte Golfslag", text);
        foreach (var part in new[] { "Zwemtest", "Wedstrijden", "Traject", "Feedback" }) Assert.DoesNotContain(part, text);
        Assert.Contains("Selectie, met Koen Kasseien en Tine Stopwatch", text);
        Assert.DoesNotContain("Watergewenning", text);  // where Lotte was years ago
        Assert.Empty((await headCoach.DossierAsync(member.Id)).Reports);  // a preview isn't kept
    }

    [Fact]
    public async Task A_report_is_kept_as_it_was_and_only_for_known_addresses()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        var member = await headCoach.FindAsync("Wout Golfslag");
        var input = await ThisSeasonAsync(headCoach);
        input.Recipients = ["an.golfslag@example.com", "vreemde@example.com"];
        Assert.Contains("vreemde@example.com", await headCoach.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, $"/members/{member.Id}/reports", input));

        input.Recipients = ["An.Golfslag@example.com", "peter.golfslag@example.com"];
        var report = await headCoach.PostAsync<PreparedReport>($"/members/{member.Id}/reports", input);
        Assert.Matches(@"^Rapport Wout Golfslag \d{4}-\d{2}-\d{2}\.pdf$", report.FileName);
        var first = await headCoach.BytesAsync(HttpMethod.Get, $"/reports/{report.Id}/pdf");
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(first, 0, 8));
        Assert.Equal(first, await headCoach.BytesAsync(HttpMethod.Get, $"/reports/{report.Id}/pdf"));

        var kept = Assert.Single((await headCoach.DossierAsync(member.Id)).Reports);
        Assert.Equal(input.Recipients, kept.Recipients);
        await headCoach.DeleteAsync($"/reports/{report.Id}");
        Assert.Empty((await headCoach.DossierAsync(member.Id)).Reports);
    }

    [Theory]
    [InlineData("Mila Plons")]    // three years old: no tests or competitions
    [InlineData("Ann Rustdag")]   // left the club
    [InlineData("Émilie Spurt")]  // accents in the name
    public async Task Every_kind_of_member_gets_a_report(string name)
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        var member = await headCoach.FindAsync(name);
        Assert.Contains(name, Text(await headCoach.BytesAsync(HttpMethod.Post, $"/members/{member.Id}/reports/preview", await ThisSeasonAsync(headCoach))));
    }

    [Fact]
    public async Task The_standard_mail_can_be_changed()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        Assert.Contains("{voornaam}", (await headCoach.GetAsync<MailTemplate>("/reports/mail-template")).Body);
        await headCoach.PutAsync("/reports/mail-template", new MailTemplateInput { Subject = "Rapport van {voornaam}", Body = "Dag {voornaam}" });
        Assert.Equal(new("Rapport van {voornaam}", "Dag {voornaam}"), await headCoach.GetAsync<MailTemplate>("/reports/mail-template"));
    }
}
