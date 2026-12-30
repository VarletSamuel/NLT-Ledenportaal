using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Ledenportaal.Api.Data;
using Ledenportaal.Api.Security;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Ledenportaal.Api.Features;

/// <summary>The two GDPR requests a member or parent can make: a copy of everything, and removal.</summary>
public static class PrivacyEndpoints
{
    public static void MapPrivacy(this IEndpointRouteBuilder api)
    {
        var member = api.MapGroup("/members/{memberId:int}").RequireAuthorization(Policies.Manager);
        member.MapGet("/export", Export);
        member.MapPost("/remove", Remove);
    }

    // ------------------------------------------------------------ export

    private static async Task<Results<FileContentHttpResult, ProblemHttpResult>> Export(int memberId, AppDb db, Dossiers dossiers, Clock clock)
    {
        if (await dossiers.GetAsync(memberId) is not { } dossier) return Answers.NotFound();
        var data = Readable(dossier, await NamesAsync(db));

        using var file = new MemoryStream();
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            var json = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
            await AddAsync(zip, "gegevens.json", Encoding.UTF8.GetBytes(JsonSerializer.Serialize(data, json)));
            await AddAsync(zip, "gegevens.html", Encoding.UTF8.GetBytes(Html(dossier.Name, data, clock.Today)));
            foreach (var report in await db.Reports.Where(r => r.MemberId == memberId).Select(r => new { r.Id, r.FileName, r.Pdf }).ToListAsync())
                await AddAsync(zip, $"rapporten/{report.Id}-{report.FileName}", report.Pdf);
        }

        db.Log(AuditActions.Export, "members", memberId, memberId);
        await db.SaveChangesAsync();
        return TypedResults.File(file.ToArray(), "application/zip", $"gegevens-lid-{memberId}.zip");
    }

    private static async Task AddAsync(ZipArchive zip, string name, byte[] content)
    {
        await using var entry = zip.CreateEntry(name).Open();
        await entry.WriteAsync(content);
    }

    private static async Task<Dictionary<string, string>> NamesAsync(AppDb db)
    {
        var names = new Dictionary<string, string>();
        foreach (var s in await db.Sports.ToListAsync()) names["sport:" + s.Code] = s.Name;
        foreach (var t in await db.TestTypes.ToListAsync()) names["test:" + t.Code] = t.Name;
        foreach (var p in await db.FtpProtocols.ToListAsync()) names["protocol:" + p.Code] = p.Name;
        foreach (var s in await db.TrajectoryStages.ToListAsync()) names["stage:" + s.Code] = s.Name;
        foreach (var d in await db.TrajectoryDecisions.ToListAsync()) names["decision:" + d.Code] = d.Name;
        foreach (var r in await db.GuardianRelations.ToListAsync()) names["relation:" + r.Code] = r.Name;
        return names;
    }

    /// <summary>Everything the portal keeps about a member, with names a parent understands.</summary>
    private static Dictionary<string, object?> Readable(MemberDossier d, Dictionary<string, string> names)
    {
        string? Name(string list, string? code) => code is null ? null : names.GetValueOrDefault($"{list}:{code}", code);
        static string? Time(decimal? seconds) => seconds is { } s ? Formats.Duration(s) : null;

        return new()
        {
            ["Gegevens"] = new Dictionary<string, object?>
            {
                ["Voornaam"] = d.FirstName, ["Achternaam"] = d.LastName, ["Geboortedatum"] = d.BirthDate, ["Geslacht"] = d.Gender,
                ["E-mail"] = d.Email, ["Telefoon"] = d.Phone, ["Lid sinds"] = d.JoinedOn, ["Gestopt op"] = d.LeftOn,
                ["Toestemming op"] = d.ConsentDate, ["Toestemming gegeven door"] = d.ConsentGivenBy,
            },
            ["Ouders en voogden"] = d.Guardians.Select(g => new Dictionary<string, object?>
            {
                ["Naam"] = g.Name, ["Relatie"] = Name("relation", g.RelationCode), ["E-mail"] = g.Email, ["Telefoon"] = g.Phone,
                ["Krijgt rapporten"] = g.ReceivesReports,
            }).ToList(),
            ["Groepen"] = d.Memberships.Select(m => new Dictionary<string, object?>
            {
                ["Seizoen"] = m.SeasonName, ["Groep"] = m.GroupName, ["Van"] = m.StartDate, ["Tot"] = m.EndDate, ["Trainers"] = string.Join(", ", m.Coaches),
            }).ToList(),
            ["Traject"] = d.Trajectory.Select(t => new Dictionary<string, object?>
            {
                ["Datum"] = t.Date, ["Traject"] = Name("stage", t.StageCode), ["Beslissing"] = Name("decision", t.DecisionCode),
                ["Reden"] = t.Reason, ["Beslist door"] = t.DecidedBy,
            }).ToList(),
            ["Testen"] = d.Tests.Select(t => new Dictionary<string, object?>
            {
                ["Datum"] = t.Date, ["Test"] = Name("test", t.TestTypeCode), ["Locatie"] = t.Location, ["Weer"] = t.Weather, ["Trainer"] = t.CoachName,
                ["Tijd"] = Time(t.DurationS), ["Afstand (m)"] = t.DistanceM, ["FTP (W)"] = t.FtpWatts, ["Protocol"] = Name("protocol", t.FtpProtocolCode),
                ["Omschrijving protocol"] = t.FtpProtocolNote, ["Gewicht (kg)"] = t.WeightKg, ["Gemiddelde hartslag"] = t.AverageHeartRate,
                ["Lactaat"] = t.Steps.Length == 0 ? null : string.Join("; ", t.Steps.Select(s =>
                    $"{Formats.Pace(s.PaceSPerKm)}/km: {Formats.Number(s.LactateMmol, 1)} mmol/l{(s.HeartRate is { } hr ? $", hartslag {hr}" : "")}")),
                ["Opmerking"] = t.Notes,
            }).ToList(),
            ["Wedstrijden"] = d.Results.Select(r => new Dictionary<string, object?>
            {
                ["Datum"] = r.Date, ["Wedstrijd"] = r.CompetitionName, ["Plaats"] = r.Location, ["Sport"] = Name("sport", r.SportCode), ["Onderdeel"] = r.Event,
                ["Categorie"] = r.Category, ["Status"] = ResultStatus.Label(r.Status), ["Totale tijd"] = Time(r.TotalS), ["Zwemmen"] = Time(r.SwimS),
                ["Wissel 1"] = Time(r.T1S), ["Fietsen"] = Time(r.BikeS), ["Wissel 2"] = Time(r.T2S), ["Lopen"] = Time(r.RunS),
                ["Plaats algemeen"] = r.OverallRank, ["Plaats categorie"] = r.CategoryRank, ["Opmerking"] = r.Notes,
            }).ToList(),
            ["Feedback"] = d.Feedback.Select(f => new Dictionary<string, object?>
            {
                ["Datum"] = f.Date, ["Trainer"] = f.AuthorName, ["Sport"] = Name("sport", f.SportCode),
                ["Zichtbaar voor"] = FeedbackVisibility.Label(f.Visibility), ["Feedback"] = f.Body,
            }).ToList(),
            ["Rapporten"] = d.Reports.Select(r => new Dictionary<string, object?>
            {
                ["Gemaakt op"] = DateOnly.FromDateTime(r.CreatedAt), ["Van"] = r.PeriodStart, ["Tot"] = r.PeriodEnd, ["Klaargezet voor"] = string.Join(", ", r.Recipients),
            }).ToList(),
        };
    }

    /// <summary>The same data as a page that opens in any browser. Columns that are empty for everyone are left out.</summary>
    private static string Html(string name, Dictionary<string, object?> data, DateOnly today)
    {
        static string Text(object? value) => WebUtility.HtmlEncode(value switch
        {
            null => "", DateOnly date => Formats.Date(date), true => "ja", false => "nee", decimal number => number.ToString(Formats.Dutch), _ => value.ToString() ?? "",
        });

        var html = new StringBuilder($$"""
            <!DOCTYPE html>
            <html lang="nl-BE"><head><meta charset="utf-8"><title>Gegevens van {{Text(name)}}</title>
            <style>body{font-family:sans-serif;margin:2rem;color:#263241}table{border-collapse:collapse;margin-bottom:2rem}
            th,td{border:1px solid #dde5ee;padding:.4rem .6rem;text-align:left;vertical-align:top}th{background:#f4f7fa}</style></head>
            <body><h1>Gegevens van {{Text(name)}}</h1><p>No Limit Team, {{Text(today)}}. Dit is alles wat het ledenportaal over dit lid bewaart.</p>

            """);
        foreach (var (title, section) in data)
        {
            html.Append($"<h2>{Text(title)}</h2>\n");
            if (section is Dictionary<string, object?> fields)
            {
                html.Append("<table>").AppendJoin("", fields.Select(f => $"<tr><th>{Text(f.Key)}</th><td>{Text(f.Value)}</td></tr>")).Append("</table>\n");
            }
            else if (section is List<Dictionary<string, object?>> { Count: > 0 } rows)
            {
                var columns = rows[0].Keys.Where(c => rows.Any(r => Text(r[c]).Length > 0)).ToList();
                html.Append("<table><tr>").AppendJoin("", columns.Select(c => $"<th>{Text(c)}</th>")).Append("</tr>")
                    .AppendJoin("", rows.Select(r => "<tr>" + string.Concat(columns.Select(c => $"<td>{Text(r[c])}</td>")) + "</tr>")).Append("</table>\n");
            }
            else html.Append("<p>Niets.</p>\n");
        }
        return html.Append("</body></html>").ToString();
    }

    // ----------------------------------------------------------- removal

    /// <summary>
    /// Deletes a member and everything that belongs to them, also from the audit log. What stays is one line without a
    /// name: that member number so-and-so was removed, by whom and when.
    /// </summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> Remove(int memberId, RemoveMemberInput input, AppDb db)
    {
        var name = await db.Members.Where(m => m.Id == memberId).Select(m => m.FirstName + " " + m.LastName).SingleOrDefaultAsync();
        if (name is null) return Answers.NotFound();
        if (!string.Equals(name, input.ConfirmName, StringComparison.CurrentCultureIgnoreCase))
            return Answers.Invalid($"Typ de volledige naam om te bevestigen: {name}.");

        await using var transaction = await db.Database.BeginTransactionAsync();
        db.AuditChanges = false;

        // Parents go along, unless they have another child at the club.
        var parents = await db.Guardians.Where(g => g.Members.Any(m => m.MemberId == memberId) && g.Members.All(m => m.MemberId == memberId))
            .Select(g => g.Id).ToListAsync();
        // The log also knows the parents who were taken off this member before.
        var everLinked = await db.AuditLog.Where(a => a.MemberId == memberId && a.Entity == "member_guardians").Select(a => a.EntityId).ToListAsync();
        everLinked.AddRange(parents.Select(id => (int?)id));

        await db.Members.Where(m => m.Id == memberId).ExecuteDeleteAsync();  // the database deletes everything that hangs below it
        await db.Guardians.Where(g => parents.Contains(g.Id)).ExecuteDeleteAsync();
        await db.AuditLog.Where(a => a.MemberId == memberId
            || (a.Entity == "guardians" && everLinked.Contains(a.EntityId) && !db.Guardians.Any(g => g.Id == a.EntityId))).ExecuteDeleteAsync();

        db.Log(AuditActions.Removed, "members", memberId, memberId);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return TypedResults.NoContent();
    }
}
