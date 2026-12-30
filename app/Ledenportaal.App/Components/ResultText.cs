using Ledenportaal.Shared;

namespace Ledenportaal.App.Components;

/// <summary>The result of a competition in words.</summary>
public static class ResultText
{
    public static string Time(ResultItem r) => (r.Status, r.TotalS) switch
    {
        (ResultStatus.Finished, { } total) => Formats.Duration(total),
        (ResultStatus.Finished, null) => "",
        _ => ResultStatus.Label(r.Status),
    };

    public static string Splits(ResultItem r) =>
        string.Join("\n", new[] { ("Zwemmen", r.SwimS), ("Wissel 1", r.T1S), ("Fietsen", r.BikeS), ("Wissel 2", r.T2S), ("Lopen", r.RunS) }
            .Where(part => part.Item2 is not null).Select(part => $"{part.Item1} {Formats.Duration(part.Item2!.Value)}"));

    public static string Rank(ResultItem r) => string.Join("\n", new[]
    {
        r.OverallRank is { } overall ? $"{overall}e algemeen" : null,
        r.CategoryRank is { } rank ? $"{rank}e in {r.Category ?? "de categorie"}" : r.Category,
    }.OfType<string>());
}
