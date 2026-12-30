using System.Net;
using System.Text;
using Ledenportaal.Shared;
using Ledenportaal.Tests.Setup;

namespace Ledenportaal.Tests;

public sealed class ImportTests(Portal portal) : IClassFixture<Portal>
{
    private static ByteArrayContent File(string text, Encoding? encoding = null) => new((encoding ?? Encoding.UTF8).GetBytes(text));

    private const string List = """
        Voornaam;Naam;Geboortedatum;Geslacht;E-mail;Groep;Lid sinds;Ouder 1 voornaam;Ouder 1 naam;E-mail ouder 1;E-mail ouder 2;Lidgeld betaald
        Zoë;Invoer;4/3/2015;meisje;;jeugd a;1/9/2025;Tom;Invoer;tom.invoer@example.com;tweede.invoer@example.com;ja
        Finn;Invoer;17-11-2017;M;;Onbekende groep;;Tom;Invoer;tom.invoer@example.com;;nee

        Lotte;GOLFSLAG;{0};V;;;;;;;;ja
        Kapot;Datum;12/13/2015;M;;;;;;;;ja
        ;Zonder;01.02.2014;X;geen-adres;;;;;;;ja
        """;

    [Fact]
    public async Task A_member_list_is_previewed_and_then_imported()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        var lotte = await headCoach.FindAsync("Lotte Golfslag");
        var text = List.Replace("{0}", lotte.BirthDate.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture));
        // The way Excel on Windows saves it.
        var windows = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;
        var preview = await headCoach.PostAsync<ImportPreview>("/import/members/preview", File(text.Replace("\n", "\r\n"), windows));

        Assert.Equal(["Lidgeld betaald"], preview.IgnoredColumns);
        Assert.Equal([ImportStatus.New, ImportStatus.New, ImportStatus.Exists, ImportStatus.Error, ImportStatus.Error], preview.Rows.Select(r => r.Status));
        var (zoe, finn, broken, nameless) = (preview.Rows[0], preview.Rows[1], preview.Rows[3], preview.Rows[4]);
        Assert.Equal(("Zoë", new DateOnly(2015, 3, 4), "v", new DateOnly(2025, 9, 1)), (zoe.Member.FirstName, zoe.Member.BirthDate, zoe.Member.Gender, zoe.Member.JoinedOn));
        Assert.Contains("ouder 2", Assert.Single(zoe.Messages));
        Assert.Contains(finn.Messages, m => m.Contains("Onbekende groep"));
        Assert.Contains(finn.Messages, m => m.Contains("Lid sinds"));
        Assert.Contains("12/13/2015", broken.Messages[0]);
        Assert.Contains(nameless.Messages, m => m.Contains("voornaam"));
        Assert.Contains(nameless.Messages, m => m.Contains("e-mailadres"));

        var input = new ImportInput { Members = [.. preview.Rows.Where(r => r.Status == ImportStatus.New).Select(r => r.Member)] };
        Assert.Equal(new ImportResult(2, 0), await headCoach.PostAsync<ImportResult>("/import/members", input));
        Assert.Equal(new ImportResult(0, 2), await headCoach.PostAsync<ImportResult>("/import/members", input));

        var dossier = await headCoach.DossierAsync("Zoë Invoer");
        Assert.Equal("Jeugd A", Assert.Single(dossier.Memberships).GroupName);
        Assert.Equal(["Finn Invoer"], dossier.Guardians.Single(g => g.Email == "tom.invoer@example.com").OtherChildren);
        Assert.Equal("Ouder Invoer", dossier.Guardians.Single(g => g.Email == "tweede.invoer@example.com").Name);
        Assert.Empty((await headCoach.DossierAsync("Finn Invoer")).Memberships);
    }

    [Theory]
    [InlineData("First name,Last name,Date of birth\nAda,Test,2015-03-04")]
    [InlineData("Prénom\tNom\tDate de naissance\nAda\tTest\t04.03.2015")]
    [InlineData("\uFEFF\"Voornaam\";\"Familienaam\";\"Geboortedatum\"\n\"Ada\";\"Test\";\"4/03/2015\"")]
    public async Task Other_programs_and_languages_work_too(string text)
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        var row = Assert.Single((await headCoach.PostAsync<ImportPreview>("/import/members/preview", File(text))).Rows);
        Assert.Equal(("Ada", "Test", new DateOnly(2015, 3, 4), ImportStatus.New), (row.Member.FirstName, row.Member.LastName, row.Member.BirthDate, row.Status));
    }

    [Theory]
    [InlineData("Naam;Adres\nTest;Straat 1", "titels")]
    [InlineData("Voornaam;Achternaam;Geboortedatum", "geen leden")]
    [InlineData("Voornaam;Achternaam;Geboortedatum\n\"Ada;Test;4/3/2015", "Regel")]
    [InlineData("", "CSV-bestand")]
    public async Task A_file_that_cant_be_used_gets_a_clear_message(string text, string expected)
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        Assert.Contains(expected, await headCoach.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/import/members/preview", File(text)));
    }

    [Fact]
    public async Task The_import_itself_checks_everything_again()
    {
        var headCoach = await portal.LoginAsync(Portal.HeadCoach);
        await headCoach.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "/import/members", new ImportInput { Members = [new() { FirstName = "Zonder", LastName = "Datum" }] });
    }
}
