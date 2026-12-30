using System.IO.Compression;
using System.Net;
using Ledenportaal.Shared;
using Ledenportaal.Tests.Setup;

namespace Ledenportaal.Tests;

/// <summary>The rights of members under the GDPR: a copy of everything, and removal.</summary>
public sealed class PrivacyTests(Portal portal, Database database) : IClassFixture<Portal>
{
    [Fact]
    public async Task The_export_contains_everything()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        var member = await headCoach.DossierAsync("Fien Wielewaal");
        await headCoach.PostAsync<PreparedReport>($"/members/{member.Id}/reports", new ReportInput { PeriodStart = new(2025, 9, 1), PeriodEnd = new(2026, 8, 31) });

        using var zip = new ZipArchive(new MemoryStream(await headCoach.BytesAsync(HttpMethod.Get, $"/members/{member.Id}/export")));
        Assert.Equal(3, zip.Entries.Count);
        foreach (var file in new[] { "gegevens.json", "gegevens.html" })
        {
            using var reader = new StreamReader(zip.GetEntry(file)!.Open());
            var text = await reader.ReadToEndAsync();
            foreach (var part in new[] { "Wielewaal", "greet.wielewaal@example.com", "Sterke eindsprint", "Zwemtest 20 minuten", "Selectie", "Jeugdtriatlon Voorbeeldstad" })
                Assert.Contains(part, text);
        }
    }

    [Fact]
    public async Task Removing_a_member_leaves_no_trace_of_them()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        var member = await headCoach.DossierAsync("Milan Kettingblad");
        // Leave traces in as many places as possible first.
        await headCoach.PutAsync($"/members/{member.Id}/guardians/{member.Guardians[0].Id}", new GuardianInput { FirstName = "Ilse", LastName = "Kettingblad-Extra", Email = "ilse.kettingblad@example.com" });
        await headCoach.PostAsync<PreparedReport>($"/members/{member.Id}/reports", new ReportInput { PeriodStart = new(2025, 9, 1), PeriodEnd = new(2026, 8, 31) });
        await headCoach.DeleteAsync($"/tests/{member.Tests[0].Id}");
        // Also a parent who was taken off this member before.
        await headCoach.PostAsync($"/members/{member.Id}/guardians", new GuardianInput { FirstName = "Bart", LastName = "Kettingblad-Vroeger", Email = "bart.kettingblad@example.com" });
        var earlier = (await headCoach.DossierAsync(member.Id)).Guardians.Single(g => g.LastName == "Kettingblad-Vroeger");
        await headCoach.DeleteAsync($"/members/{member.Id}/guardians/{earlier.Id}");
        Assert.Contains("Kettingblad-Vroeger", await DumpAsync());

        await headCoach.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, $"/members/{member.Id}/remove", new RemoveMemberInput { ConfirmName = "Milan" });
        await headCoach.PostAsync($"/members/{member.Id}/remove", new RemoveMemberInput { ConfirmName = "milan kettingblad" });

        await headCoach.RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/members/{member.Id}");
        Assert.DoesNotContain("kettingblad", await DumpAsync(), StringComparison.OrdinalIgnoreCase);  // the whole database, every table
        Assert.Equal("removed|members", await portal.SqlAsync($"SELECT action, entity FROM audit_log WHERE member_id = {member.Id}"));
    }

    [Fact]
    public async Task Removing_a_member_keeps_the_parents_of_a_brother_or_sister()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        var (lotte, wout) = (await headCoach.DossierAsync("Lotte Golfslag"), await headCoach.DossierAsync("Wout Golfslag"));
        await headCoach.PostAsync($"/members/{lotte.Id}/remove", new RemoveMemberInput { ConfirmName = "Lotte Golfslag" });
        var after = await headCoach.DossierAsync(wout.Id);
        Assert.Equal(wout.Guardians.Select(g => g.Email), after.Guardians.Select(g => g.Email));
        Assert.All(after.Guardians, g => Assert.Empty(g.OtherChildren));
        Assert.Equal(wout.Tests.Length, after.Tests.Length);
    }

    private async Task<string> DumpAsync() => (await database.RunAsync($"pg_dump -U owner --data-only {portal.DatabaseName}")).Stdout;
}
