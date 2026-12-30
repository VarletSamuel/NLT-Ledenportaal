using Ledenportaal.Shared;

namespace Ledenportaal.App.Components;

public static class Periods
{
    /// <summary>The name of the season when the period is exactly one season, otherwise the two dates.</summary>
    public static string Text(DateOnly start, DateOnly end, Lookups names) =>
        names.Seasons.FirstOrDefault(s => s.StartDate == start && s.EndDate == end)?.Name ?? $"{Formats.Date(start)} tot {Formats.Date(end)}";
}
