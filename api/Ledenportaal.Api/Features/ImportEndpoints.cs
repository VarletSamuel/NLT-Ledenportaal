using Ledenportaal.Api.Data;
using Ledenportaal.Api.Security;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Ledenportaal.Api.Features;

/// <summary>Adds members from a file, in two steps: first a preview without saving anything, then the import itself.</summary>
public static class ImportEndpoints
{
    private const int MaxBytes = 2_000_000;

    public static void MapImport(this IEndpointRouteBuilder api)
    {
        var import = api.MapGroup("/import/members").RequireAuthorization(Policies.Manager);
        import.MapPost("/preview", Preview);
        import.MapPost("", Import);
    }

    private static async Task<Results<Ok<ImportPreview>, ProblemHttpResult>> Preview(HttpRequest request, AppDb db, MemberAccess access, Clock clock)
    {
        if (request.ContentLength is null or 0 or > MaxBytes) return Answers.Invalid("Kies een CSV-bestand van hoogstens 2 MB.");
        var file = new byte[request.ContentLength.Value];
        await request.Body.ReadExactlyAsync(file);

        var (lines, ignored, problem) = MemberFile.Read(file);
        if (problem is not null) return Answers.Invalid(problem);
        if (lines.Count == 0) return Answers.Invalid("Er staan geen leden in dit bestand.");

        var season = await access.CurrentSeasonAsync();
        var groups = await GroupsAsync(db);
        var known = await KnownPeopleAsync(db);
        var rows = new List<ImportRow>();
        foreach (var (lineNo, member, errors, notes) in lines)
        {
            if (member.JoinedOn is null && !errors.Any(e => e.Contains("lid sinds")))
            {
                member.JoinedOn = season is not null && season.StartDate <= clock.Today ? season.StartDate : clock.Today;
                notes.Add($"\"Lid sinds\" is niet ingevuld en wordt {Formats.Date(member.JoinedOn.Value)}.");
            }
            if (member.GroupName is { } name && !groups.ContainsKey(name))
                notes.Add($"De groep \"{name}\" bestaat niet of is niet actief. Dit lid komt nog in geen enkele groep.");
            else if (member.GroupName is not null && season is null)
                notes.Add("Er is nog geen seizoen, dus dit lid komt nog niet in een groep.");

            // A date that couldn't be read is already reported; "fill in a date" would only confuse.
            errors.AddRange(Problems(member).Where(p => errors.Count == 0 || !p.StartsWith("Vul")));
            var isNew = member.BirthDate is null || known.Add(Person(member.FirstName, member.LastName, member.BirthDate.Value));
            var status = errors.Count > 0 ? ImportStatus.Error : isNew ? ImportStatus.New : ImportStatus.Exists;
            rows.Add(new(lineNo, status, status == ImportStatus.Exists ? [] : [.. errors, .. notes], member));
        }
        return TypedResults.Ok(new ImportPreview([.. rows], ignored));
    }

    private static async Task<Results<Ok<ImportResult>, ProblemHttpResult>> Import(ImportInput input, AppDb db, MemberAccess access)
    {
        foreach (var member in input.Members)
            if (Problems(member) is { Count: > 0 } problems)
                return Answers.Invalid($"{member.FirstName} {member.LastName}: {string.Join(" ", problems)}");

        var season = await access.CurrentSeasonAsync();
        var groups = await GroupsAsync(db);
        var known = await KnownPeopleAsync(db);
        var imported = 0;
        foreach (var line in input.Members)
        {
            // Also stops the same file from being imported twice.
            if (!known.Add(Person(line.FirstName, line.LastName, line.BirthDate!.Value))) continue;

            var member = new Member();
            MemberEndpoints.Apply(line, member);
            foreach (var parent in line.Guardians)
            {
                var guardian = await MemberEndpoints.FindOrCreateGuardianAsync(parent, db);
                if (member.Guardians.All(g => g.Guardian != guardian))
                    member.Guardians.Add(new MemberGuardian { Guardian = guardian, RelationCode = parent.RelationCode, ReceivesReports = parent.ReceivesReports });
            }
            if (season is not null && line.GroupName is not null && groups.TryGetValue(line.GroupName, out var groupId) && member.JoinedOn <= season.EndDate)
            {
                var start = member.JoinedOn > season.StartDate ? member.JoinedOn : season.StartDate;
                member.Memberships.Add(new GroupMembership { GroupId = groupId, SeasonId = season.Id, StartDate = start });
            }
            db.Members.Add(member);
            imported++;
        }
        await db.SaveChangesAsync();
        return TypedResults.Ok(new ImportResult(imported, input.Members.Count - imported));
    }

    private static List<string> Problems(ImportMember member) =>
        [.. Requests.Validate(member), .. member.Guardians.SelectMany(Requests.Validate).Select(p => $"Ouder: {p}").Distinct()];

    private static async Task<Dictionary<string, int>> GroupsAsync(AppDb db) =>
        await db.Groups.Where(g => g.IsActive).ToDictionaryAsync(g => g.Name, g => g.Id, StringComparer.OrdinalIgnoreCase);

    private static async Task<HashSet<string>> KnownPeopleAsync(AppDb db) =>
        [.. (await db.Members.Select(m => new { m.FirstName, m.LastName, m.BirthDate }).ToListAsync()).Select(m => Person(m.FirstName, m.LastName, m.BirthDate))];

    private static string Person(string firstName, string lastName, DateOnly birthDate) => $"{firstName}|{lastName}|{birthDate:O}".ToLowerInvariant();
}
