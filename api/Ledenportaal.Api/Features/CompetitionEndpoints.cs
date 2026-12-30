using Ledenportaal.Api.Data;
using Ledenportaal.Api.Security;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Ledenportaal.Api.Features;

/// <summary>Competitions are visible to every coach; results only for the members a coach may see. Coaches can correct their own entries for a day.</summary>
public static class CompetitionEndpoints
{
    public static void MapCompetitions(this IEndpointRouteBuilder api)
    {
        api.MapGet("/competitions", List);
        api.MapGet("/competitions/{id:int}", Get);
        api.MapPost("/competitions", Create);
        api.MapPut("/competitions/{id:int}", Update);
        api.MapDelete("/competitions/{id:int}", Delete).RequireAuthorization(Policies.Manager);
        api.MapPost("/competitions/{id:int}/results", AddResult);
        api.MapPut("/results/{id:int}", UpdateResult);
        api.MapDelete("/results/{id:int}", DeleteResult).RequireAuthorization(Policies.Manager);
    }

    private static async Task<Ok<CompetitionItem[]>> List(AppDb db, MemberAccess access)
    {
        var visible = (await access.VisibleMembersAsync()).Select(m => m.Id);
        return TypedResults.Ok(await db.Competitions.OrderByDescending(c => c.CompetitionDate).ThenBy(c => c.Name)
            .Select(c => new CompetitionItem(c.Id, c.Name, c.CompetitionDate, c.Location, c.SportCode, c.Results.Count(r => visible.Contains(r.MemberId))))
            .ToArrayAsync());
    }

    private static async Task<Results<Ok<CompetitionDetail>, ProblemHttpResult>> Get(int id, AppDb db, MemberAccess access, Corrections corrections)
    {
        var competition = await db.Competitions.Where(c => c.Id == id)
            .Select(c => new CompetitionItem(c.Id, c.Name, c.CompetitionDate, c.Location, c.SportCode, 0)).SingleOrDefaultAsync();
        if (competition is null) return Answers.NotFound();

        var results = await (await access.VisibleMembersAsync()).SelectMany(m => m.Results).Where(r => r.CompetitionId == id)
            .OrderBy(r => r.Event).ThenBy(r => r.TotalS == null).ThenBy(r => r.TotalS).ThenBy(r => r.Member.LastName)
            .Select(Projections.Result).ToArrayAsync();
        results = await corrections.MarkAsync(results, "competition_results", r => r.Id, (r, can) => r with { CanEdit = can });
        var canEdit = await corrections.RefuseAsync("competitions", id) is null;
        return TypedResults.Ok(new CompetitionDetail(competition with { ResultCount = results.Length, CanEdit = canEdit }, results));
    }

    private static async Task<Ok<int>> Create(CompetitionInput input, AppDb db, CurrentUser me)
    {
        var competition = new Competition { CreatedBy = me.Id };
        Apply(input, competition);
        db.Competitions.Add(competition);
        await db.SaveChangesAsync();
        return TypedResults.Ok(competition.Id);
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Update(int id, CompetitionInput input, AppDb db, Corrections corrections)
    {
        if (await db.Competitions.FindAsync(id) is not { } competition) return Answers.NotFound();
        if (await corrections.RefuseAsync("competitions", id) is { } refusal) return refusal;
        Apply(input, competition);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Delete(int id, AppDb db)
    {
        if (await db.Competitions.FindAsync(id) is not { } competition) return Answers.NotFound();
        if (await db.CompetitionResults.AnyAsync(r => r.CompetitionId == id))
            return Answers.Conflict("Deze wedstrijd heeft resultaten. Verwijder die eerst.");
        db.Competitions.Remove(competition);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> AddResult(int id, ResultInput input, AppDb db, MemberAccess access, CurrentUser me)
    {
        if (!await db.Competitions.AnyAsync(c => c.Id == id) || !await access.CanSeeAsync(input.MemberId)) return Answers.NotFound();
        var result = new CompetitionResult { CompetitionId = id, MemberId = input.MemberId, CreatedBy = me.Id };
        Apply(input, result);
        db.CompetitionResults.Add(result);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> UpdateResult(int id, ResultInput input, AppDb db, MemberAccess access, Corrections corrections)
    {
        if (await db.CompetitionResults.FindAsync(id) is not { } result || !await access.CanSeeAsync(result.MemberId)) return Answers.NotFound();
        if (await corrections.RefuseAsync("competition_results", id) is { } refusal) return refusal;
        Apply(input, result);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteResult(int id, AppDb db)
    {
        if (await db.CompetitionResults.FindAsync(id) is not { } result) return Answers.NotFound();
        db.CompetitionResults.Remove(result);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static void Apply(CompetitionInput input, Competition competition) =>
        (competition.Name, competition.CompetitionDate, competition.Location, competition.SportCode) =
        (input.Name, input.Date!.Value, input.Location, input.SportCode);

    private static void Apply(ResultInput input, CompetitionResult result)
    {
        (result.Event, result.Category, result.Status, result.Notes) = (input.Event ?? "", input.Category, input.Status, input.Notes);
        (result.TotalS, result.SwimS, result.T1S, result.BikeS, result.T2S, result.RunS) =
            (input.TotalS, input.SwimS, input.T1S, input.BikeS, input.T2S, input.RunS);
        (result.OverallRank, result.CategoryRank) = (input.OverallRank, input.CategoryRank);
    }
}
