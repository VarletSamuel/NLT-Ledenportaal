using Ledenportaal.Shared;

namespace Ledenportaal.Tests;

/// <summary>Times, paces and charts. These need no database.</summary>
public sealed class CalculationTests
{
    [Theory]
    [InlineData("12:15", "735")]
    [InlineData("1215", "735")]
    [InlineData("1:02:03", "3723")]
    [InlineData("10203", "3723")]
    [InlineData("45", "45")]
    [InlineData("1:05,3", "65.3")]
    [InlineData("1:05.30", "65.3")]
    [InlineData("95:30", "5730")]
    public void Times_are_read_the_way_people_type_them(string text, string expected)
    {
        Assert.True(Formats.TryParseDuration(text, out var seconds));
        Assert.Equal(Exact(expected), seconds);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0:00")]
    [InlineData("12:75")]
    [InlineData("1:95:30")]
    [InlineData("twaalf")]
    [InlineData("-5")]
    [InlineData("1:2:3:4")]
    [InlineData("1:05,345")]
    [InlineData("1234567")]
    public void Typing_errors_in_times_are_refused(string text) => Assert.False(Formats.TryParseDuration(text, out _));

    [Theory]
    [InlineData("735", "12:15")]
    [InlineData("3723", "1:02:03")]
    [InlineData("65.3", "1:05,3")]
    [InlineData("65.25", "1:05,25")]
    [InlineData("5", "0:05")]
    public void Times_are_written_the_way_people_read_them(string seconds, string expected) => Assert.Equal(expected, Formats.Duration(Exact(seconds)));

    [Theory]
    [InlineData("51,6", "51.6")]
    [InlineData("51.6", "51.6")]
    [InlineData(" 180 ", "180")]
    public void Numbers_can_have_a_comma_or_a_point(string text, string expected)
    {
        Assert.True(Formats.TryParseNumber(text, out var number));
        Assert.Equal(Exact(expected), number);
    }

    [Fact]
    public void Paces_and_watts_per_kilogram()
    {
        Assert.Equal(120, Metrics.SecondsPer100M(1200, 1000));
        Assert.Equal(245, Metrics.SecondsPerKm(735, 3));
        Assert.Equal(3.5m, Metrics.WattsPerKg(182, 52));
        Assert.Equal(15, Formats.Age(new(2011, 6, 24), new(2026, 12, 30)));
        Assert.Equal(14, Formats.Age(new(2011, 12, 31), new(2026, 12, 30)));
    }

    [Fact]
    public void The_pace_at_4_mmol_lies_between_two_measurements()
    {
        LactateStep[] steps = [new(300, 2, null), new(240, 6, null)];
        // 4 mmol/l is halfway, and so is the speed: between 12 and 15 km/h.
        Assert.Equal(1000 / (13.5m / 3.6m), Metrics.PaceAtLactate(steps, 4)!.Value, 6);
        Assert.Null(Metrics.PaceAtLactate(steps, 8));  // wasn't measured, so isn't guessed
        Assert.Null(Metrics.PaceAtLactate(steps, 1));
        Assert.Null(Metrics.PaceAtLactate([], 4));
    }

    [Theory]
    [InlineData(TestTypeCodes.Run3Km, "735", "729", "6 s sneller")]
    [InlineData(TestTypeCodes.Run3Km, "700", "765", "1:05 trager")]
    [InlineData(TestTypeCodes.BikeFtp, "150", "155", "5 W hoger")]
    [InlineData(TestTypeCodes.Swim20Min, "120.4", "119.6", "gelijk")]
    public void Progress_is_said_in_words(string type, string previous, string current, string expected) =>
        Assert.Equal(expected, Metrics.ChangeText(type, Exact(previous), Exact(current)));

    /// <summary>A test attribute can't hold a decimal, and 65.3 isn't exact as a double.</summary>
    private static decimal Exact(string number) => decimal.Parse(number, System.Globalization.CultureInfo.InvariantCulture);

    private static TestItem Test(int year, decimal seconds) =>
        new(year, 1, "Test", TestTypeCodes.Run3Km, new(year, 10, 10), "", 1, "", "", null, seconds, null, null, null, null, null, null, []);

    [Fact]
    public void A_chart_stays_within_its_frame_and_faster_is_higher()
    {
        foreach (var width in new[] { 280.0, 640 })
        {
            var chart = TestCharts.Progress(TestTypeCodes.Run3Km, "run", [Test(2019, 900), Test(2022, 760), Test(2026, 701)], width, 200)!;
            var points = Assert.Single(chart.Lines).Points;
            Assert.All(points, p => Assert.InRange(p.X, chart.Left, chart.Right));
            Assert.All(points, p => Assert.InRange(p.Y, chart.Top, chart.Bottom));
            Assert.True(points[0].X < points[1].X && points[1].X < points[2].X);
            Assert.True(points[0].Y > points[1].Y && points[1].Y > points[2].Y);
            Assert.InRange(chart.YTicks.Count, 2, 6);
            Assert.All(chart.XTicks, t => Assert.InRange(t.Position, chart.Left, chart.Right));
        }
    }

    [Fact]
    public void A_chart_works_with_one_result_and_isnt_made_without_any()
    {
        Assert.Single(TestCharts.Progress(TestTypeCodes.Run3Km, "run", [Test(2026, 701)], 400, 200)!.Lines[0].Points);
        Assert.Null(TestCharts.Progress(TestTypeCodes.Run3Km, "run", [], 400, 200));
        Assert.Null(TestCharts.LactateCurves([], 400, 200));
        Assert.Null(TestCharts.WattsPerKg([], 400, 200));
    }

    [Fact]
    public void An_empty_line_in_a_test_day_is_recognised()
    {
        Assert.True(new TestResultInput { DurationS = 1200 }.IsEmpty(TestTypeCodes.Swim20Min));  // the time is filled in beforehand
        Assert.False(new TestResultInput { DurationS = 1200, DistanceM = 900 }.IsEmpty(TestTypeCodes.Swim20Min));
        Assert.True(new TestResultInput { Steps = [new()] }.IsEmpty(TestTypeCodes.RunLactate));
    }
}
