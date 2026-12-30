using System.Globalization;
using System.Net;
using System.Text;

namespace Ledenportaal.Shared;

/// <summary>The club colours, in a shade that is easy to read on white.</summary>
public static class SportColors
{
    public static string Line(string? sportCode) => sportCode switch
    {
        "swim" => "#0b87b8",
        "bike" => "#d11f1f",
        "run" => "#4f8a1c",
        _ => "#0a6c9c",
    };

    /// <summary>From old to new: the newest curve is the darkest.</summary>
    public static readonly string[] RunByAge = ["#8fb85f", "#639735", "#37670f"];
}

public sealed record ChartPoint(decimal X, decimal Y, string XText, string YText);
public sealed record ChartLine(string Name, string Color, IReadOnlyList<ChartPoint> Points);
public sealed record ChartReference(decimal Y, string Label);

/// <summary>One axis. The first step that gives at most five intervals is used.</summary>
public sealed record ChartAxis(Func<decimal, string> Label, decimal[] Steps, bool Reversed = false, bool FromZero = false)
{
    public static ChartAxis Time(bool faster) => new(Formats.Pace, [1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 1200], Reversed: faster);
    public static readonly ChartAxis Watts = new(v => Formats.Number(v), [5, 10, 20, 25, 50, 100, 200]);
    public static readonly ChartAxis WattsPerKg = new(v => Formats.Number(v, 1), [0.1m, 0.2m, 0.5m, 1, 2]);
    public static readonly ChartAxis Lactate = new(v => Formats.Number(v), [1, 2, 5, 10], FromZero: true);

    /// <summary>For dates, given as day numbers. The marks are at the start of a year or a quarter.</summary>
    public static readonly ChartAxis Dates = new(v => "", []);
}

public sealed record ChartTick(double Position, string Label);
public sealed record PlacedPoint(double X, double Y, ChartPoint Point);
public sealed record PlacedLine(ChartLine Line, IReadOnlyList<PlacedPoint> Points)
{
    public string Path => string.Join(' ', Points.Select((p, i) => $"{(i == 0 ? 'M' : 'L')}{ChartLayout.N(p.X)} {ChartLayout.N(p.Y)}"));
}

/// <summary>
/// Works out where everything in a line chart goes. The app draws it with a tooltip, the PDF report without, but both
/// from this one calculation.
/// </summary>
public sealed class ChartLayout
{
    public const string Ink = "#263241", MutedInk = "#5b6673", GridColor = "#e3e9ef";
    private static readonly string[] Months = ["jan", "feb", "mrt", "apr", "mei", "jun", "jul", "aug", "sep", "okt", "nov", "dec"];

    public double Width { get; private init; }
    public double Height { get; private init; }
    public double Left { get; private init; }
    public double Right { get; private init; }
    public double Top { get; private init; }
    public double Bottom { get; private init; }
    public IReadOnlyList<ChartTick> XTicks { get; private init; } = [];
    public IReadOnlyList<ChartTick> YTicks { get; private init; } = [];
    public IReadOnlyList<PlacedLine> Lines { get; private init; } = [];
    public (double Position, string Label)? Reference { get; private init; }

    public static ChartLayout Create(IReadOnlyList<ChartLine> lines, double width, double height, ChartAxis x, ChartAxis y, ChartReference? reference = null)
    {
        var points = lines.SelectMany(l => l.Points).ToList();
        if (points.Count == 0) throw new ArgumentException("A chart needs at least one point.");

        var yValues = points.Select(p => p.Y).Concat(reference is null ? [] : [reference.Y]).ToList();
        var (yMin, yMax, yMarks) = Marks(yValues.Min(), yValues.Max(), y);
        var labelWidth = yMarks.Max(m => y.Label(m).Length) * 6.6 + 10;
        // Room on the right for the value at the end of the line.
        var (left, right, top, bottom) = (labelWidth, width - 14, 20.0, height - 24);

        var isDates = ReferenceEquals(x, ChartAxis.Dates);
        var (xMin, xMax, xMarks) = isDates ? DateMarks(points.Min(p => p.X), points.Max(p => p.X), width) : PointMarks(points, width);

        double PlaceX(decimal value) => Place(value, xMin, xMax, left + 8, right - 8, x.Reversed);
        double PlaceY(decimal value) => Place(value, yMin, yMax, bottom, top, y.Reversed);

        return new ChartLayout
        {
            Width = width, Height = height, Left = left, Right = right, Top = top, Bottom = bottom,
            YTicks = [.. yMarks.Select(m => new ChartTick(PlaceY(m), y.Label(m)))],
            XTicks = [.. xMarks.Select(m => new ChartTick(PlaceX(m), isDates ? DateLabel(m, xMax - xMin) : x.Label(m)))],
            Lines = [.. lines.Select(l => new PlacedLine(l, [.. l.Points.OrderBy(p => p.X).Select(p => new PlacedPoint(PlaceX(p.X), PlaceY(p.Y), p))]))],
            Reference = reference is null ? null : (PlaceY(reference.Y), reference.Label),
        };
    }

    private static double Place(decimal value, decimal min, decimal max, double from, double to, bool reversed)
    {
        var share = (double)((value - min) / (max - min));
        return from + (reversed ? 1 - share : share) * (to - from);
    }

    private static (decimal Min, decimal Max, List<decimal> Marks) Marks(decimal min, decimal max, ChartAxis axis)
    {
        if (axis.FromZero) min = 0;
        var step = axis.Steps.FirstOrDefault(s => (max - min) / s <= 4, axis.Steps[^1]);
        var (low, high) = (Math.Floor(min / step) * step, Math.Ceiling(max / step) * step);
        if (low == high) (low, high) = (low - step, high + step);
        var marks = new List<decimal>();
        for (var mark = low; mark <= high; mark += step) marks.Add(mark);
        return (low, high, marks);
    }

    /// <summary>For an axis of measured paces: a mark at every pace, as far as they fit next to each other.</summary>
    private static (decimal Min, decimal Max, List<decimal> Marks) PointMarks(List<ChartPoint> points, double width)
    {
        var (min, max) = (points.Min(p => p.X), points.Max(p => p.X));
        if (min == max) (min, max) = (min - 10, max + 10);
        decimal[] steps = [5, 10, 15, 20, 30, 60, 120];
        var step = steps.FirstOrDefault(s => (double)((max - min) / s) * 48 <= width - 60, 300);
        var marks = new List<decimal>();
        for (var mark = Math.Ceiling(min / step) * step; mark <= max; mark += step) marks.Add(mark);
        return (min, max, marks);
    }

    private static (decimal Min, decimal Max, List<decimal> Marks) DateMarks(decimal min, decimal max, double width)
    {
        if (max - min < 60) (min, max) = (min - 45, max + 45);  // one test, or two close together
        var (first, last) = (DateOnly.FromDayNumber((int)min), DateOnly.FromDayNumber((int)max));
        var room = Math.Max(2, (int)((width - 60) / 52));
        // Every quarter if that fits, otherwise every year, every other year, and so on.
        foreach (var months in new[] { 3, 12, 24, 36, 60, 120 })
        {
            var marks = new List<decimal>();
            for (var date = new DateOnly(first.Year, 1, 1); date <= last; date = date.AddMonths(months))
                if (date >= first) marks.Add(date.DayNumber);
            if (marks.Count <= room) return (min, max, marks);
        }
        return (min, max, []);
    }

    private static string DateLabel(decimal dayNumber, decimal range)
    {
        var date = DateOnly.FromDayNumber((int)dayNumber);
        return date.Month == 1 ? date.Year.ToString() : range > 1000 ? "" : Months[date.Month - 1];
    }

    /// <summary>A coordinate, always with a point: a comma would break the drawing.</summary>
    public static string N(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    /// <summary>The chart as a still picture, for the PDF report.</summary>
    public string ToSvg()
    {
        static string Text(double x, double y, string text, string anchor, string color, bool bold = false) =>
            $"""<text x="{N(x)}" y="{N(y)}" font-family="Lato" font-size="10" text-anchor="{anchor}" fill="{color}"{(bold ? " font-weight=\"bold\"" : "")}>{WebUtility.HtmlEncode(text)}</text>""";

        var svg = new StringBuilder($"""<svg xmlns="http://www.w3.org/2000/svg" width="{N(Width)}" height="{N(Height)}" viewBox="0 0 {N(Width)} {N(Height)}">""");
        foreach (var tick in YTicks)
        {
            svg.Append($"""<line x1="{N(Left)}" x2="{N(Right)}" y1="{N(tick.Position)}" y2="{N(tick.Position)}" stroke="{GridColor}" stroke-width="1"/>""");
            svg.Append(Text(Left - 6, tick.Position + 3.5, tick.Label, "end", MutedInk));
        }
        foreach (var tick in XTicks) svg.Append(Text(tick.Position, Height - 8, tick.Label, "middle", MutedInk));
        if (Reference is { } reference)
        {
            svg.Append($"""<line x1="{N(Left)}" x2="{N(Right)}" y1="{N(reference.Position)}" y2="{N(reference.Position)}" stroke="{MutedInk}" stroke-width="1.5" stroke-dasharray="6 4"/>""");
            svg.Append(Text(Left + 4, reference.Position - 5, reference.Label, "start", MutedInk));
        }
        foreach (var line in Lines)
        {
            svg.Append($"""<path d="{line.Path}" fill="none" stroke="{line.Line.Color}" stroke-width="2" stroke-linejoin="round" stroke-linecap="round"/>""");
            foreach (var p in line.Points)
                svg.Append($"""<circle cx="{N(p.X)}" cy="{N(p.Y)}" r="4" fill="{line.Line.Color}" stroke="#ffffff" stroke-width="2"/>""");
        }
        if (Lines is [var only])
        {
            var end = only.Points[^1];
            var label = Text(Math.Min(end.X, Right), end.Y - 9, end.Point.YText, end.X > Width - 60 ? "end" : "middle", Ink, bold: true);
            svg.Append(label.Replace("<text ", "<text stroke=\"#ffffff\" stroke-width=\"4\" ")).Append(label);  // a white edge, so a grid line doesn't run through it
        }
        return svg.Append("</svg>").ToString();
    }
}

/// <summary>Turns test results into charts.</summary>
public static class TestCharts
{
    /// <summary>The progress of one type of test over the years, or null without results.</summary>
    public static ChartLayout? Progress(string testTypeCode, string sportCode, IEnumerable<TestItem> tests, double width, double height)
    {
        var points = tests.Where(t => t.TestTypeCode == testTypeCode).Select(t => (t.Date, Headline: Metrics.Headline(t))).Where(t => t.Headline is not null)
            .Select(t => new ChartPoint(t.Date.DayNumber, t.Headline!.Value.Value, Formats.Date(t.Date), Metrics.HeadlineText(testTypeCode, t.Headline.Value.Value)))
            .ToList();
        if (points.Count == 0) return null;
        var axis = testTypeCode == TestTypeCodes.BikeFtp ? ChartAxis.Watts : ChartAxis.Time(faster: true);
        return ChartLayout.Create([new(Metrics.HeadlineLabel(testTypeCode), SportColors.Line(sportCode), points)], width, height, ChartAxis.Dates, axis);
    }

    /// <summary>Watts per kilogram, in a chart of its own: a second scale in the same chart would mislead.</summary>
    public static ChartLayout? WattsPerKg(IEnumerable<TestItem> tests, double width, double height)
    {
        var points = tests.Where(t => t is { TestTypeCode: TestTypeCodes.BikeFtp, FtpWatts: not null, WeightKg: not null })
            .Select(t => (t.Date, Value: Metrics.WattsPerKg(t.FtpWatts!.Value, t.WeightKg!.Value)))
            .Select(t => new ChartPoint(t.Date.DayNumber, t.Value, Formats.Date(t.Date), Formats.Number(t.Value, 2) + " W/kg")).ToList();
        return points.Count == 0 ? null
            : ChartLayout.Create([new("Watt per kg", SportColors.Line("bike"), points)], width, height, ChartAxis.Dates, ChartAxis.WattsPerKg);
    }

    /// <summary>The curves of the last three lactate tests: slow on the left, fast on the right.</summary>
    public static ChartLayout? LactateCurves(IEnumerable<TestItem> tests, double width, double height)
    {
        var last = tests.Where(t => t.TestTypeCode == TestTypeCodes.RunLactate && t.Steps.Length > 0).OrderByDescending(t => t.Date).Take(3).Reverse().ToList();
        if (last.Count == 0) return null;
        var lines = last.Select((t, i) => new ChartLine(Formats.Date(t.Date), SportColors.RunByAge[i + 3 - last.Count],
            [.. t.Steps.Select(s => new ChartPoint(s.PaceSPerKm, s.LactateMmol, Formats.Pace(s.PaceSPerKm) + " /km",
                Formats.Number(s.LactateMmol, 1) + " mmol/l" + (s.HeartRate is { } hr ? $", {hr} bpm" : "")))])).ToList();
        return ChartLayout.Create(lines, width, height, ChartAxis.Time(faster: true), ChartAxis.Lactate, new ChartReference(4, "4 mmol/l"));
    }
}
