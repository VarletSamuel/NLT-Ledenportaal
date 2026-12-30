using Ledenportaal.Shared;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Ledenportaal.Api.Reports;

/// <summary>What goes into a report. Made by <see cref="ReportContent.Create"/>, which leaves out everything internal.</summary>
public sealed record ReportContent(
    string Name, DateOnly BirthDate, DateOnly JoinedOn, DateOnly PeriodStart, DateOnly PeriodEnd, string PeriodName, DateOnly MadeOn,
    string? Message, string? CurrentStage,
    MembershipItem[] Groups, TestItem[] TestsInPeriod, TestItem[] AllTests, ResultItem[] Results, TrajectoryItem[] Trajectory, FeedbackItem[] Feedback)
{
    /// <summary>
    /// The report goes to members and parents. So only feedback marked as shared, and a trajectory without the reason
    /// behind a decision.
    /// </summary>
    public static ReportContent Create(MemberDossier d, ReportInput input, string periodName, DateOnly today)
    {
        var (start, end) = (input.PeriodStart!.Value, input.PeriodEnd!.Value);
        bool InPeriod(DateOnly date) => date >= start && date <= end;
        var tests = input.IncludeTests ? d.Tests.Where(t => t.Date <= end).Select(t => t with { Notes = null }).ToArray() : [];
        var lastStep = d.Trajectory.Where(t => t.Date <= end).OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).FirstOrDefault();

        return new ReportContent(
            d.Name, d.BirthDate, d.JoinedOn, start, end, periodName, today, input.Message,
            input.IncludeTrajectory && lastStep is { DecisionCode: not DecisionCodes.Stop } ? lastStep.StageCode : null,
            [.. d.Memberships.Where(m => m.StartDate <= end && m.LastDay >= start).OrderBy(m => m.StartDate)],
            [.. tests.Where(t => InPeriod(t.Date))],
            tests,
            input.IncludeCompetitions ? [.. d.Results.Where(r => InPeriod(r.Date)).Select(r => r with { Notes = null })] : [],
            input.IncludeTrajectory ? [.. d.Trajectory.Where(t => InPeriod(t.Date)).Select(t => t with { Reason = null })] : [],
            input.IncludeFeedback ? [.. d.Feedback.Where(f => f.Visibility == FeedbackVisibility.Shared && InPeriod(f.Date))] : []);
    }
}

/// <summary>The PDF for the member and parents.</summary>
public sealed class ReportDocument(ReportContent content, Lookups lists) : IDocument
{
    private const string Blue = "#0a6c9c", Ink = "#263241", Muted = "#5b6673", Rule = "#dde5ee", Wash = "#f4f7fa";
    private const float ChartWidth = 499, ChartHeight = 130;

    private static readonly byte[] Logo = ReadLogo();

    public DocumentMetadata GetMetadata() => new() { Title = $"Sportief rapport van {content.Name}", Author = "No Limit Team", Language = "nl-BE" };

    public void Compose(IDocumentContainer document) => document.Page(page =>
    {
        page.Size(PageSizes.A4);
        page.Margin(48);
        page.DefaultTextStyle(style => style.FontFamily("Lato").FontSize(10).FontColor(Ink).LineHeight(1.35f));
        page.Header().ShowOnce().Element(Header);
        page.Content().PaddingTop(16).Column(column =>
        {
            column.Spacing(18);
            column.Item().Element(Summary);
            if (content.Message is not null) column.Item().Element(Message);
            // A chart and its table stay together on one page, unless they are longer than a page.
            foreach (var type in lists.TestTypes.Where(t => content.TestsInPeriod.Any(i => i.TestTypeCode == t.Code)))
                column.Item().PreventPageBreak().Element(c => Test(c, type));
            if (content.Results.Length > 0) column.Item().PreventPageBreak().Element(Competitions);
            if (content.Trajectory.Length > 0) column.Item().PreventPageBreak().Element(Trajectory);
            if (content.Feedback.Length > 0) column.Item().Element(Feedback);
        });
        page.Footer().PaddingTop(12).Row(row =>
        {
            var readers = Formats.Age(content.BirthDate, content.MadeOn) < 18 ? $"{content.Name} en de ouders" : content.Name;
            row.RelativeItem().Text($"Vertrouwelijk: alleen bedoeld voor {readers}. Gemaakt op {Formats.Date(content.MadeOn)}.").FontSize(8).FontColor(Muted);
            row.ConstantItem(60).AlignRight().Text(text =>
            {
                text.DefaultTextStyle(style => style.FontSize(8).FontColor(Muted));
                text.CurrentPageNumber();
                text.Span(" / ");
                text.TotalPages();
            });
        });
    });

    private void Header(IContainer container) => container.PaddingBottom(4).Row(row =>
    {
        row.RelativeItem().AlignBottom().Column(column =>
        {
            column.Item().Text("Sportief rapport").FontSize(12).FontColor(Muted);
            column.Item().Text(content.Name).FontSize(24).Bold().FontColor(Blue).LineHeight(1.1f);
            column.Item().Text($"{content.PeriodName} ({Formats.Date(content.PeriodStart)} tot en met {Formats.Date(content.PeriodEnd)})").FontColor(Muted);
        });
        row.ConstantItem(96).AlignRight().Image(Logo).FitWidth();
    });

    private void Summary(IContainer container) => container.Background(Wash).Padding(12).Column(column =>
    {
        void Line(string label, string value) => column.Item().Row(row =>
        {
            row.ConstantItem(92).Text(label).FontColor(Muted);
            row.RelativeItem().Text(value);
        });

        Line("Geboren", $"{Formats.Date(content.BirthDate)} ({Formats.Age(content.BirthDate, content.PeriodEnd < content.MadeOn ? content.PeriodEnd : content.MadeOn)} jaar)");
        Line("Lid sinds", Formats.Date(content.JoinedOn));
        foreach (var group in content.Groups)
            Line(content.Groups.Length > 1 ? group.SeasonName : "Groep", group.GroupName + (group.Coaches.Length > 0 ? $", met {string.Join(" en ", group.Coaches)}" : ""));
        if (content.CurrentStage is { } stage) Line("Traject", lists.StageName(stage));
    });

    private void Message(IContainer container) => container.Column(column =>
    {
        column.Item().Element(c => Heading(c, "Van de hoofdtrainer"));
        column.Item().Text(content.Message!);
    });

    private void Test(IContainer container, TestTypeItem type)
    {
        var all = content.AllTests.Where(t => t.TestTypeCode == type.Code).OrderBy(t => t.Date).ToList();
        var chart = type.Code == TestTypeCodes.RunLactate
            ? TestCharts.LactateCurves(all, ChartWidth, ChartHeight + 30)
            : TestCharts.Progress(type.Code, type.SportCode, all, ChartWidth, ChartHeight);

        container.Column(column =>
        {
            column.Item().Element(c => Heading(c, type.Name));
            if (Progress(type.Code, all) is { } progress) column.Item().PaddingBottom(4).Text(progress);
            if (chart is not null)
            {
                column.Item().Text(ChartCaption(type.Code)).FontSize(8).FontColor(Muted);
                if (type.Code == TestTypeCodes.RunLactate) column.Item().Element(c => Legend(c, chart));
                column.Item().Width(ChartWidth).Height((float)chart.Height).Svg(chart.ToSvg());
            }
            column.Item().PaddingTop(4).Element(c => TestTable(c, type.Code, [.. all.Where(t => t.Date >= content.PeriodStart).OrderByDescending(t => t.Date)]));
        });
    }

    private static string? Progress(string typeCode, List<TestItem> all)
    {
        var values = all.Select(Metrics.Headline).Where(v => v is not null).Select(v => v!.Value.Value).ToList();
        if (values.Count == 0) return null;
        var text = $"{Metrics.HeadlineLabel(typeCode)}: {Metrics.HeadlineText(typeCode, values[^1])}";
        return values.Count > 1 ? $"{text}, {Metrics.ChangeText(typeCode, values[^2], values[^1])} dan de vorige test".Replace("gelijk dan", "gelijk aan") + "." : text + ".";
    }

    private static string ChartCaption(string typeCode) => typeCode switch
    {
        TestTypeCodes.BikeFtp => "FTP in watt.",
        TestTypeCodes.RunLactate => "Lactaat (mmol/l) per tempo (minuten per km), van rustig naar snel. Hoe verder de curve naar rechts ligt, hoe beter.",
        _ => $"{Metrics.HeadlineLabel(typeCode)}. Hoger in de grafiek is sneller.",
    };

    private static void Legend(IContainer container, ChartLayout chart) => container.Row(row =>
    {
        row.Spacing(12);
        foreach (var line in chart.Lines)
            row.AutoItem().Text(text =>
            {
                text.Span("\u2014 ").Bold().FontColor(line.Line.Color);
                text.Span(line.Line.Name).FontSize(8);
            });
    });

    private void TestTable(IContainer container, string typeCode, TestItem[] tests)
    {
        string?[] Row(TestItem t) => typeCode switch
        {
            TestTypeCodes.Swim20Min => [Formats.Duration(t.DurationS!.Value), $"{t.DistanceM} m", Metrics.HeadlineText(typeCode, Metrics.Headline(t)!.Value.Value)],
            TestTypeCodes.Run3Km => [Formats.Duration(t.DurationS!.Value), Formats.Pace(Metrics.SecondsPerKm(t.DurationS!.Value, 3)) + " /km"],
            TestTypeCodes.BikeFtp => [$"{t.FtpWatts} W", t.WeightKg is { } kg ? Formats.Number(Metrics.WattsPerKg(t.FtpWatts!.Value, kg), 2) + " W/kg" : null, lists.ProtocolName(t.FtpProtocolCode!)],
            _ => [Metrics.Headline(t) is { } h ? Metrics.HeadlineText(typeCode, h.Value) : null,
                string.Join("  \u00b7  ", t.Steps.Select(s => $"{Formats.Pace(s.PaceSPerKm)}\u00a0/km\u00a0=\u00a0{Formats.Number(s.LactateMmol, 1)}"))],
        };
        string[] columns = typeCode switch
        {
            TestTypeCodes.Swim20Min => ["Tijd", "Afstand", "Tempo"],
            TestTypeCodes.Run3Km => ["Tijd", "Tempo"],
            TestTypeCodes.BikeFtp => ["FTP", "Per kg", "Protocol"],
            _ => ["Bij 4 mmol/l", "Lactaat per tempo (mmol/l)"],
        };
        // The steps of a lactate test need the width that the location and weather take up in the other tables.
        if (typeCode == TestTypeCodes.RunLactate)
            Table(container, [62, 70, 0], ["Datum", .. columns], tests.Select(t => (string?[])[Formats.Date(t.Date), .. Row(t)]));
        else
            Table(container, [62, .. columns.Select(_ => 82f), 0, 0], ["Datum", .. columns, "Locatie", "Weer"],
                tests.Select(t => (string?[])[Formats.Date(t.Date), .. Row(t), t.Location, t.Weather]));
    }

    private void Competitions(IContainer container) => container.Column(column =>
    {
        column.Item().Element(c => Heading(c, "Wedstrijden"));
        column.Item().Element(c => Table(c, [62, 0, 0, 58, 50, 58], ["Datum", "Wedstrijd", "Onderdeel", "Tijd", "Plaats", "Categorie"],
            content.Results.OrderByDescending(r => r.Date).Select(r => (string?[])
            [
                Formats.Date(r.Date), r.CompetitionName, r.Event,
                r.Status == ResultStatus.Finished ? r.TotalS is { } time ? Formats.Duration(time) : null : r.Status.ToUpperInvariant(),
                r.OverallRank?.ToString(), r.CategoryRank is { } rank ? $"{rank} ({r.Category ?? "-"})" : r.Category,
            ])));
    });

    private void Trajectory(IContainer container) => container.Column(column =>
    {
        column.Item().Element(c => Heading(c, "Traject"));
        foreach (var step in content.Trajectory.OrderByDescending(t => t.Date))
            column.Item().Text($"{Formats.Date(step.Date)}: {lists.StageName(step.StageCode)}, {lists.DecisionName(step.DecisionCode).ToLowerInvariant()}");
    });

    private void Feedback(IContainer container) => container.Column(column =>
    {
        column.Item().EnsureSpace(80).Element(c => Heading(c, "Feedback van de trainers"));
        foreach (var item in content.Feedback.OrderByDescending(f => f.Date))
            column.Item().PaddingBottom(8).PreventPageBreak().BorderLeft(2).BorderColor(SportColors.Line(item.SportCode)).PaddingLeft(10).Column(entry =>
            {
                entry.Item().Text($"{lists.SportName(item.SportCode)}, {item.AuthorName}, {Formats.Date(item.Date)}").FontSize(8).FontColor(Muted);
                entry.Item().Text(item.Body);
            });
    });

    private static void Heading(IContainer container, string text) =>
        container.PaddingBottom(4).Text(text).FontSize(14).Bold().FontColor(Blue);

    /// <summary>A width of 0 means: share what is left.</summary>
    private static void Table(IContainer container, float[] widths, string[] headers, IEnumerable<string?[]> rows) => container.Table(table =>
    {
        table.ColumnsDefinition(columns =>
        {
            foreach (var width in widths)
                if (width == 0) columns.RelativeColumn();
                else columns.ConstantColumn(width);
        });
        table.Header(header =>
        {
            foreach (var text in headers) header.Cell().BorderBottom(1).BorderColor(Muted).PaddingVertical(3).PaddingRight(6).Text(text).FontSize(9).SemiBold();
        });
        foreach (var row in rows)
            foreach (var text in row) table.Cell().PreventPageBreak().BorderBottom(0.5f).BorderColor(Rule).PaddingVertical(3).PaddingRight(6).Text(text ?? "").FontSize(9);
    });

    private static byte[] ReadLogo()
    {
        using var stream = typeof(ReportDocument).Assembly.GetManifestResourceStream("Ledenportaal.Api.Reports.nlt-logo.png")!;
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }
}
