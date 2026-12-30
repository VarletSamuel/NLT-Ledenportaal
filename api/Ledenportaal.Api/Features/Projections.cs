using System.Linq.Expressions;
using Ledenportaal.Api.Data;
using Ledenportaal.Shared;

namespace Ledenportaal.Api.Features;

/// <summary>How a record becomes what the app shows. In one place, so a test looks the same on every page.</summary>
public static class Projections
{
    public static readonly Expression<Func<Test, TestItem>> Test = t => new TestItem(
        t.Id, t.MemberId, t.Member.FirstName + " " + t.Member.LastName, t.TestTypeCode, t.TestDate, t.Location,
        t.CoachId, t.Coach.FirstName + " " + t.Coach.LastName, t.Weather, t.Notes, t.DurationS, t.DistanceM,
        t.FtpWatts, t.FtpProtocolCode, t.FtpProtocolNote, t.WeightKg, t.AverageHeartRate,
        t.Steps.OrderBy(s => s.StepNo).Select(s => new LactateStep(s.PaceSPerKm, s.LactateMmol, s.HeartRate)).ToArray());

    public static readonly Expression<Func<CompetitionResult, ResultItem>> Result = r => new ResultItem(
        r.Id, r.CompetitionId, r.Competition.Name, r.Competition.CompetitionDate, r.Competition.Location, r.Competition.SportCode,
        r.MemberId, r.Member.FirstName + " " + r.Member.LastName, r.Event, r.Category, r.Status,
        r.TotalS, r.SwimS, r.T1S, r.BikeS, r.T2S, r.RunS, r.OverallRank, r.CategoryRank, r.Notes);

    public static readonly Expression<Func<Feedback, FeedbackItem>> Feedback = f => new FeedbackItem(
        f.Id, f.AuthorId, f.Author.FirstName + " " + f.Author.LastName, f.FeedbackDate, f.SportCode, f.Visibility, f.Body);

    public static readonly Expression<Func<TrajectoryStep, TrajectoryItem>> Trajectory = s => new TrajectoryItem(
        s.Id, s.StageCode, s.DecisionCode, s.DecisionDate, s.Reason, s.DecidedByUser.FirstName + " " + s.DecidedByUser.LastName);
}
