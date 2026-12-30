using Ledenportaal.Api.Data;
using Ledenportaal.Api.Reports;
using Ledenportaal.Api.Security;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;

namespace Ledenportaal.Api.Features;

/// <summary>Reports for members and parents. Only the head coach and admins make them.</summary>
public static class ReportEndpoints
{
    private const string SubjectKey = "report_mail_subject", BodyKey = "report_mail_body";

    public static void MapReports(this IEndpointRouteBuilder api)
    {
        var manage = api.MapGroup("").RequireAuthorization(Policies.Manager);
        manage.MapPost("/members/{memberId:int}/reports/preview", Preview);
        manage.MapPost("/members/{memberId:int}/reports", Create);
        manage.MapGet("/reports/{id:int}/pdf", Download);
        manage.MapDelete("/reports/{id:int}", Delete);
        manage.MapGet("/reports/mail-template", GetTemplate);
        manage.MapPut("/reports/mail-template", SetTemplate);
    }

    private static async Task<Results<FileContentHttpResult, ProblemHttpResult>> Preview(
        int memberId, ReportInput input, Dossiers dossiers, AppDb db, Clock clock)
    {
        if (await dossiers.GetAsync(memberId) is not { } dossier) return Answers.NotFound();
        return TypedResults.File(await RenderAsync(dossier, input, db, clock), "application/pdf");
    }

    /// <summary>Keeps the PDF exactly as it was made, with the addresses it was meant for.</summary>
    private static async Task<Results<Ok<PreparedReport>, ProblemHttpResult>> Create(
        int memberId, ReportInput input, Dossiers dossiers, AppDb db, CurrentUser me, Clock clock)
    {
        if (await dossiers.GetAsync(memberId) is not { } dossier) return Answers.NotFound();

        // A report about a child must not go to a stranger because of a typing error.
        var known = dossier.Guardians.Select(g => g.Email).Append(dossier.Email).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (input.Recipients.Find(r => !known.Contains(r)) is { } unknown)
            return Answers.Invalid($"{unknown} staat niet bij dit lid of de ouders. Voeg het adres eerst toe aan hun gegevens.");

        var report = new Report
        {
            MemberId = memberId, PeriodStart = input.PeriodStart!.Value, PeriodEnd = input.PeriodEnd!.Value,
            FileName = FileName(dossier.Name, clock.Today), Pdf = await RenderAsync(dossier, input, db, clock),
            Recipients = [.. input.Recipients.Distinct(StringComparer.OrdinalIgnoreCase)], CreatedBy = me.Id,
        };
        db.Reports.Add(report);
        await db.SaveChangesAsync();
        return TypedResults.Ok(new PreparedReport(report.Id, report.FileName));
    }

    private static async Task<Results<FileContentHttpResult, ProblemHttpResult>> Download(int id, AppDb db)
    {
        var report = await db.Reports.Where(r => r.Id == id).Select(r => new { r.Pdf, r.FileName }).SingleOrDefaultAsync();
        return report is null ? Answers.NotFound() : TypedResults.File(report.Pdf, "application/pdf", report.FileName);
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Delete(int id, AppDb db)
    {
        if (await db.Reports.FindAsync(id) is not { } report) return Answers.NotFound();
        db.Reports.Remove(report);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<byte[]> RenderAsync(MemberDossier dossier, ReportInput input, AppDb db, Clock clock)
    {
        var (start, end) = (input.PeriodStart!.Value, input.PeriodEnd!.Value);
        var season = await db.Seasons.Where(s => s.StartDate == start && s.EndDate == end).Select(s => s.Name).SingleOrDefaultAsync();
        var lists = new Lookups(
            await db.Sports.Select(s => new SportItem(s.Code, s.Name, s.IsDiscipline)).ToArrayAsync(),
            await db.TestTypes.OrderBy(t => t.SortOrder).Select(t => new TestTypeItem(t.Code, t.Name, t.SportCode)).ToArrayAsync(),
            await db.FtpProtocols.Select(p => new CodeName(p.Code, p.Name)).ToArrayAsync(),
            await db.TrajectoryStages.Select(s => new CodeName(s.Code, s.Name)).ToArrayAsync(),
            await db.TrajectoryDecisions.Select(d => new CodeName(d.Code, d.Name)).ToArrayAsync(),
            [], [], null, [], [], [], []);
        var content = ReportContent.Create(dossier, input, season is null ? "Periode" : $"Seizoen {season}", clock.Today);
        return new ReportDocument(content, lists).GeneratePdf();
    }

    private static string FileName(string name, DateOnly today) =>
        $"Rapport {string.Concat(name.Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '\''))} {today:yyyy-MM-dd}.pdf";

    // ----------------------------------------------- standard text of the mail

    private static async Task<Ok<MailTemplate>> GetTemplate(AppDb db)
    {
        var settings = await db.Settings.Where(s => s.Key == SubjectKey || s.Key == BodyKey).ToDictionaryAsync(s => s.Key, s => s.Value);
        return TypedResults.Ok(new MailTemplate(settings.GetValueOrDefault(SubjectKey, ""), settings.GetValueOrDefault(BodyKey, "")));
    }

    private static async Task<NoContent> SetTemplate(MailTemplateInput input, AppDb db)
    {
        foreach (var (key, value) in new[] { (SubjectKey, input.Subject), (BodyKey, input.Body) })
        {
            if (await db.Settings.FindAsync(key) is { } setting) setting.Value = value;
            else db.Settings.Add(new Setting { Key = key, Value = value });
        }
        db.Log(AuditActions.Update, "settings", details: new { subject = input.Subject });
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }
}
