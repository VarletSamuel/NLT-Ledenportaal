using Ledenportaal.Api.Data;
using Ledenportaal.Api.Security;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Ledenportaal.Api.Features;

/// <summary>Trajectories (decided by the head coach) and feedback (from every coach of the member, who can correct their own for a day).</summary>
public static class CoachingEndpoints
{
    public static void MapCoaching(this IEndpointRouteBuilder api)
    {
        var member = api.MapGroup("/members/{memberId:int}").AddEndpointFilter(Requests.RequireMemberAccess);
        member.MapPost("/feedback", AddFeedback);
        member.MapPost("/trajectory", AddStep).RequireAuthorization(Policies.Manager);

        api.MapPut("/feedback/{id:int}", UpdateFeedback);

        var manage = api.MapGroup("").RequireAuthorization(Policies.Manager);
        manage.MapDelete("/feedback/{id:int}", DeleteFeedback);
        manage.MapPut("/trajectory/{id:int}", UpdateStep);
        manage.MapDelete("/trajectory/{id:int}", DeleteStep);
    }

    private static async Task<NoContent> AddFeedback(int memberId, FeedbackInput input, AppDb db, CurrentUser me)
    {
        var feedback = new Feedback { MemberId = memberId, AuthorId = me.Id };
        Apply(input, feedback);
        db.Feedback.Add(feedback);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> UpdateFeedback(
        int id, FeedbackInput input, AppDb db, MemberAccess access, Corrections corrections)
    {
        if (await db.Feedback.FindAsync(id) is not { } feedback || !await access.CanSeeAsync(feedback.MemberId)) return Answers.NotFound();
        if (await corrections.RefuseAsync("feedback", id) is { } refusal) return refusal;
        Apply(input, feedback);  // the author stays the one who wrote it
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteFeedback(int id, AppDb db)
    {
        if (await db.Feedback.FindAsync(id) is not { } feedback) return Answers.NotFound();
        db.Feedback.Remove(feedback);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> AddStep(int memberId, TrajectoryInput input, AppDb db, CurrentUser me)
    {
        var step = new TrajectoryStep { MemberId = memberId, DecidedBy = me.Id };
        Apply(input, step);
        db.TrajectorySteps.Add(step);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> UpdateStep(int id, TrajectoryInput input, AppDb db)
    {
        if (await db.TrajectorySteps.FindAsync(id) is not { } step) return Answers.NotFound();
        Apply(input, step);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteStep(int id, AppDb db)
    {
        if (await db.TrajectorySteps.FindAsync(id) is not { } step) return Answers.NotFound();
        db.TrajectorySteps.Remove(step);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static void Apply(FeedbackInput input, Feedback feedback) =>
        (feedback.FeedbackDate, feedback.SportCode, feedback.Visibility, feedback.Body) =
        (input.Date!.Value, input.SportCode, input.Visibility, input.Body);

    private static void Apply(TrajectoryInput input, TrajectoryStep step) =>
        (step.StageCode, step.DecisionCode, step.DecisionDate, step.Reason) =
        (input.StageCode, input.DecisionCode, input.Date!.Value, input.Reason);
}
