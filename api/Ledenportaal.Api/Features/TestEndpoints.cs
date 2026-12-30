using Ledenportaal.Api.Data;
using Ledenportaal.Api.Security;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Ledenportaal.Api.Features;

/// <summary>Test results. Coaches add them and can correct their own for a day; the head coach and admins change and delete them.</summary>
public static class TestEndpoints
{
    public static void MapTests(this IEndpointRouteBuilder api)
    {
        api.MapGet("/tests", List);
        api.MapPost("/tests", Create);
        api.MapPut("/tests/{id:int}", Update);
        api.MapDelete("/tests/{id:int}", Delete).RequireAuthorization(Policies.Manager);
    }

    private static async Task<Ok<TestItem[]>> List(DateOnly from, DateOnly to, string? type, int? groupId, MemberAccess access, Corrections corrections, Clock clock)
    {
        var members = await access.VisibleMembersAsync();
        if (groupId is not null)
        {
            var today = clock.Today;
            var seasonId = (await access.CurrentSeasonAsync())?.Id;
            members = members.Where(m => m.Memberships.Any(ms =>
                ms.GroupId == groupId && ms.SeasonId == seasonId && (ms.EndDate == null || ms.EndDate >= today)));
        }

        var tests = await members.SelectMany(m => m.Tests)
            .Where(t => t.TestDate >= from && t.TestDate <= to && (type == null || t.TestTypeCode == type))
            .OrderByDescending(t => t.TestDate).ThenBy(t => t.TestTypeCode).ThenBy(t => t.Member.LastName).ThenBy(t => t.Member.FirstName)
            .Select(Projections.Test).ToArrayAsync();
        return TypedResults.Ok(await corrections.MarkAsync(tests, "tests", t => t.Id, (t, can) => t with { CanEdit = can }));
    }

    /// <summary>Saves the results of one test day: for everyone, or for nobody if something isn't right.</summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> Create(TestSessionInput input, AppDb db, MemberAccess access, CurrentUser me)
    {
        if (input.Results.Count == 0) return Answers.Invalid("Vul minstens één resultaat in.");

        var memberIds = input.Results.Select(r => r.MemberId).ToList();
        var names = await (await access.VisibleMembersAsync()).Where(m => memberIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.FirstName + " " + m.LastName);
        if (names.Count != memberIds.Count) return Answers.NotFound("Je hebt geen toegang tot een van deze leden, of iemand staat er dubbel in.");
        if (await Problems(input, names, db) is { } problems) return problems;

        var date = input.Date!.Value;
        var done = await db.Tests.Where(t => memberIds.Contains(t.MemberId) && t.TestTypeCode == input.TestTypeCode && t.TestDate == date)
            .Select(t => t.MemberId).ToListAsync();
        if (done.Count > 0) return Answers.Conflict($"Deze test is op {Formats.Date(date)} al ingevuld voor {string.Join(", ", done.Select(id => names[id]))}.");

        foreach (var result in input.Results)
        {
            var test = new Test { MemberId = result.MemberId, CreatedBy = me.Id };
            Apply(input, result, test);
            db.Tests.Add(test);
        }
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Update(int id, TestSessionInput input, AppDb db, MemberAccess access, Corrections corrections)
    {
        var test = await db.Tests.Include(t => t.Member).Include(t => t.Steps).SingleOrDefaultAsync(t => t.Id == id);
        if (test is null || !await access.CanSeeAsync(test.MemberId)) return Answers.NotFound();
        if (await corrections.RefuseAsync("tests", id) is { } refusal) return refusal;
        // A test keeps its type and its athlete; for another one, delete it and enter it again.
        if (input.Results is not [var result] || input.TestTypeCode != test.TestTypeCode) return Answers.Invalid("Stuur precies één resultaat van hetzelfde type.");
        var name = $"{test.Member.FirstName} {test.Member.LastName}";
        if (await Problems(input, new() { [result.MemberId] = name }, db) is { } problems) return problems;
        if (await db.Tests.AnyAsync(t => t.Id != id && t.MemberId == test.MemberId && t.TestTypeCode == test.TestTypeCode && t.TestDate == input.Date))
            return Answers.Conflict($"{name} heeft op {Formats.Date(input.Date!.Value)} al een test van dit type.");

        var before = Steps(test);
        Apply(input, result, test);
        var after = Steps(test);
        if (!before.SequenceEqual(after)) db.Log(AuditActions.Update, "tests", id, test.MemberId, new { steps = new[] { before, after } });

        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Delete(int id, AppDb db)
    {
        var test = await db.Tests.Include(t => t.Steps).SingleOrDefaultAsync(t => t.Id == id);
        if (test is null) return Answers.NotFound();
        if (test.Steps.Count > 0) db.Log(AuditActions.Delete, "lactate_steps", id, test.MemberId, new { steps = Steps(test) });
        db.Tests.Remove(test);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<ProblemHttpResult?> Problems(TestSessionInput input, Dictionary<int, string> names, AppDb db)
    {
        var problems = input.Results.SelectMany(r => r.Problems(input.TestTypeCode).Select(p => $"{names.GetValueOrDefault(r.MemberId)}: {p}.")).ToList();
        if (problems.Count > 0) return Answers.Invalid(string.Join("\n", problems));

        var isCoach = await db.Users.AnyAsync(u => u.Id == input.CoachId && u.Roles.Any(r => r.RoleCode == RoleCodes.Coach || r.RoleCode == RoleCodes.HeadCoach));
        return isCoach ? null : Answers.Invalid("Kies wie de test afneemt.");
    }

    /// <summary>Copies only the fields that belong to this type of test.</summary>
    private static void Apply(TestSessionInput input, TestResultInput result, Test test)
    {
        var type = input.TestTypeCode;
        var isFtp = type == TestTypeCodes.BikeFtp;
        test.TestTypeCode = type;
        test.TestDate = input.Date!.Value;
        test.Location = input.Location;
        test.CoachId = input.CoachId;
        test.Weather = input.Weather;
        test.Notes = result.Notes;
        test.DurationS = type is TestTypeCodes.Swim20Min or TestTypeCodes.Run3Km ? result.DurationS : null;
        test.DistanceM = type is TestTypeCodes.Swim20Min ? result.DistanceM : null;
        test.FtpWatts = isFtp ? result.FtpWatts : null;
        test.FtpProtocolCode = isFtp ? result.FtpProtocolCode : null;
        test.FtpProtocolNote = isFtp && result.FtpProtocolCode == FtpProtocolCodes.Other ? result.FtpProtocolNote : null;
        test.WeightKg = isFtp ? result.WeightKg : null;
        test.AverageHeartRate = isFtp ? result.AverageHeartRate : null;

        if (type != TestTypeCodes.RunLactate) return;
        var steps = result.Steps.OrderByDescending(s => s.PaceSPerKm).ToList();
        test.Steps.RemoveAll(s => s.StepNo > steps.Count);
        for (var i = 0; i < steps.Count; i++)
        {
            var row = test.Steps.Find(s => s.StepNo == i + 1);
            if (row is null) test.Steps.Add(row = new LactateStepRow { StepNo = i + 1 });
            (row.PaceSPerKm, row.LactateMmol, row.HeartRate) = (steps[i].PaceSPerKm!.Value, steps[i].LactateMmol!.Value, steps[i].HeartRate);
        }
    }

    private static string[] Steps(Test test) =>
        [.. test.Steps.OrderBy(s => s.StepNo).Select(s => $"{Formats.Pace(s.PaceSPerKm)}/km: {Formats.Number(s.LactateMmol, 1)} mmol/l, {s.HeartRate?.ToString() ?? "-"} bpm")];
}
