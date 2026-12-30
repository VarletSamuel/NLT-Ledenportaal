namespace Ledenportaal.Shared;

/// <summary>What the portal calculates from the test results.</summary>
public static class Metrics
{
    public static decimal SecondsPer100M(decimal durationS, int distanceM) => durationS / distanceM * 100;

    public static decimal SecondsPerKm(decimal durationS, decimal distanceKm) => durationS / distanceKm;

    public static decimal WattsPerKg(int watts, decimal weightKg) => watts / weightKg;

    /// <summary>
    /// The pace at which a given lactate value is reached, on a straight line (in speed) between the two
    /// measurements around it. Null when the test didn't go through that value: the portal doesn't guess beyond
    /// what was measured.
    /// </summary>
    public static decimal? PaceAtLactate(IEnumerable<LactateStep> steps, decimal lactate)
    {
        var slowToFast = steps.OrderByDescending(s => s.PaceSPerKm).ToList();
        for (var i = 1; i < slowToFast.Count; i++)
        {
            var (before, after) = (slowToFast[i - 1], slowToFast[i]);
            if (before.LactateMmol > lactate || after.LactateMmol < lactate || before.LactateMmol == after.LactateMmol) continue;

            var share = (lactate - before.LactateMmol) / (after.LactateMmol - before.LactateMmol);
            var (speedBefore, speedAfter) = (1000m / before.PaceSPerKm, 1000m / after.PaceSPerKm);
            return 1000m / (speedBefore + share * (speedAfter - speedBefore));
        }
        return null;
    }

    /// <summary>
    /// The one number that shows progress for a test, or null if it has none. For a pace or a time, lower is better.
    /// </summary>
    public static (decimal Value, bool LowerIsBetter)? Headline(TestItem test) => test.TestTypeCode switch
    {
        TestTypeCodes.Swim20Min when test is { DurationS: { } time, DistanceM: { } distance } => (SecondsPer100M(time, distance), true),
        TestTypeCodes.Run3Km when test.DurationS is { } time => (time, true),
        TestTypeCodes.BikeFtp when test.FtpWatts is { } watts => (watts, false),
        TestTypeCodes.RunLactate when PaceAtLactate(test.Steps, 4) is { } pace => (pace, true),
        _ => null,
    };

    /// <summary>The headline as text, such as "2:01 /100 m", "12:15" or "150 W".</summary>
    public static string HeadlineText(string testTypeCode, decimal value) => testTypeCode switch
    {
        TestTypeCodes.Swim20Min => Formats.Pace(value) + " /100 m",
        TestTypeCodes.Run3Km => Formats.Duration(value),
        TestTypeCodes.BikeFtp => Formats.Number(value) + " W",
        TestTypeCodes.RunLactate => Formats.Pace(value) + " /km",
        _ => Formats.Number(value, 1),
    };

    /// <summary>What the headline of this type of test means.</summary>
    public static string HeadlineLabel(string testTypeCode) => testTypeCode switch
    {
        TestTypeCodes.Swim20Min => "Tempo per 100 m",
        TestTypeCodes.Run3Km => "Tijd op 3 km",
        TestTypeCodes.BikeFtp => "FTP",
        TestTypeCodes.RunLactate => "Tempo bij 4 mmol/l",
        _ => "Resultaat",
    };

    /// <summary>The change since the previous test: "6 s sneller", "5 W hoger" or "gelijk".</summary>
    public static string ChangeText(string testTypeCode, decimal previous, decimal current)
    {
        var isTime = testTypeCode != TestTypeCodes.BikeFtp;
        var difference = isTime
            ? Math.Round(current, MidpointRounding.AwayFromZero) - Math.Round(previous, MidpointRounding.AwayFromZero)
            : current - previous;
        if (difference == 0) return "gelijk";
        var size = Math.Abs(difference);
        return isTime
            ? $"{(size < 60 ? $"{size:0} s" : Formats.Duration(size))} {(difference < 0 ? "sneller" : "trager")}"
            : $"{size:0} W {(difference > 0 ? "hoger" : "lager")}";
    }
}
