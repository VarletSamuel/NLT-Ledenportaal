using System.Globalization;

namespace Ledenportaal.App.Components;

public static class SearchText
{
    /// <summary>"emi" finds "Émilie": capitals and accents don't matter.</summary>
    public static bool Matches(string text, string search) =>
        CultureInfo.CurrentCulture.CompareInfo.IndexOf(text, search.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}
