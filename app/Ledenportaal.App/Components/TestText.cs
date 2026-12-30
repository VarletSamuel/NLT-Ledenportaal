using Ledenportaal.Shared;

namespace Ledenportaal.App.Components;

/// <summary>The result of a test in words. The same everywhere, so a test always looks familiar.</summary>
public static class TestText
{
    public static string Result(TestItem test) => Metrics.Headline(test) is { } headline ? Metrics.HeadlineText(test.TestTypeCode, headline.Value) : "";

    public static IEnumerable<string> Details(TestItem test, Lookups lists)
    {
        switch (test.TestTypeCode)
        {
            case TestTypeCodes.Swim20Min:
                yield return $"{Formats.Number(test.DistanceM ?? 0)} m in {Formats.Duration(test.DurationS ?? 0)}";
                break;
            case TestTypeCodes.Run3Km:
                yield return $"{Formats.Pace(Metrics.SecondsPerKm(test.DurationS ?? 0, 3))} /km";
                break;
            case TestTypeCodes.BikeFtp:
                if (test.WeightKg is { } kg)
                    yield return $"{Formats.Number(Metrics.WattsPerKg(test.FtpWatts ?? 0, kg), 2)} W/kg, gewicht {kg.ToString("0.#", Formats.Dutch)} kg";
                if (test.AverageHeartRate is { } rate) yield return $"Hartslag {rate}";
                yield return lists.ProtocolName(test.FtpProtocolCode ?? "") + (test.FtpProtocolNote is { } note ? $": {note}" : "");
                break;
            case TestTypeCodes.RunLactate:
                foreach (var step in test.Steps)
                    yield return $"{Formats.Pace(step.PaceSPerKm)} /km: {Formats.Number(step.LactateMmol, 1)} mmol/l" + (step.HeartRate is { } hr ? $", hartslag {hr}" : "");
                break;
        }
    }
}
