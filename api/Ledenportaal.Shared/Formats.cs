using System.Globalization;

namespace Ledenportaal.Shared;

/// <summary>Reads and writes times, numbers and dates the way the club writes them.</summary>
public static class Formats
{
    public static readonly CultureInfo Dutch = CultureInfo.GetCultureInfo("nl-BE");

    public static string Date(DateOnly date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    public static string Number(decimal value, int decimals = 0) => value.ToString("N" + decimals, Dutch);

    /// <summary>735 becomes "12:15", 3723 becomes "1:02:03" and 65.3 becomes "1:05,3".</summary>
    public static string Duration(decimal seconds)
    {
        seconds = Math.Round(seconds, 2);
        var whole = (int)Math.Floor(seconds);
        var (hours, minutes, rest) = (whole / 3600, whole / 60 % 60, whole % 60);
        var text = hours > 0 ? $"{hours}:{minutes:00}:{rest:00}" : $"{minutes}:{rest:00}";
        var fraction = seconds - whole;
        return fraction == 0 ? text : text + "," + fraction.ToString("0.##", CultureInfo.InvariantCulture)[2..];
    }

    /// <summary>A pace, rounded to whole seconds: "2:01".</summary>
    public static string Pace(decimal seconds) => Duration(Math.Round(seconds, MidpointRounding.AwayFromZero));

    /// <summary>
    /// Reads "12:15", "1:02:03" and "1:05,3". Digits without a colon are read from the right, so that a phone's
    /// number pad is enough: "1215" is 12:15 and "10203" is 1:02:03.
    /// </summary>
    public static bool TryParseDuration(string? text, out decimal seconds)
    {
        seconds = 0;
        text = text?.Trim().Replace(',', '.') ?? "";
        if (text.Length == 0) return false;

        var fraction = 0m;
        var dot = text.IndexOf('.');
        if (dot >= 0)
        {
            var decimals = text[(dot + 1)..];
            if (decimals.Length is 0 or > 2 || !decimals.All(char.IsAsciiDigit)) return false;
            fraction = decimal.Parse("0." + decimals, CultureInfo.InvariantCulture);
            text = text[..dot];
        }

        if (!text.Contains(':'))
        {
            if (text.Length is 0 or > 6 || !text.All(char.IsAsciiDigit)) return false;
            text = text.PadLeft(6, '0');
            text = $"{text[..2]}:{text[2..4]}:{text[4..]}";
        }

        var parts = text.Split(':');
        if (parts.Length > 3 || parts.Any(p => p.Length is 0 or > 3 || !p.All(char.IsAsciiDigit))) return false;

        var numbers = parts.Select(p => int.Parse(p, CultureInfo.InvariantCulture)).ToArray();
        if (numbers[^1] > 59) return false;
        // "95:30" is fine, but "1:95:30" is a typing error.
        if (numbers.Length == 3 && numbers[0] > 0 && numbers[1] > 59) return false;

        seconds = numbers.Aggregate(0m, (total, n) => total * 60 + n) + fraction;
        return seconds > 0;
    }

    /// <summary>Reads a number with a comma or a point: "51,6" and "51.6".</summary>
    public static bool TryParseNumber(string? text, out decimal value) =>
        decimal.TryParse(text?.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);

    public static int Age(DateOnly birthDate, DateOnly on)
    {
        var age = on.Year - birthDate.Year;
        return birthDate.AddYears(age) > on ? age - 1 : age;
    }
}
