using System.ComponentModel.DataAnnotations;

namespace Ledenportaal.Shared;

/// <summary>One test day: what everyone shares, and a result per member.</summary>
public class TestSessionInput : IValidatableObject
{
    [Required(ErrorMessage = "Kies een test.")]
    public string TestTypeCode { get; set; } = "";

    [Required(ErrorMessage = "Vul een datum in.")]
    public DateOnly? Date { get; set; }

    [Required(ErrorMessage = "Vul een locatie in.")]
    [StringLength(200, ErrorMessage = "De locatie is te lang.")]
    public string Location { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Kies wie de test afneemt.")]
    public int CoachId { get; set; }

    [Required(ErrorMessage = "Vul de weersomstandigheden in, of \"Binnen\".")]
    [StringLength(200, ErrorMessage = "De omschrijving van het weer is te lang.")]
    public string Weather { get; set; } = "";

    public List<TestResultInput> Results { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        // One day of margin, because the server and the phone can be in different time zones.
        if (Date > DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1))
            yield return new("De datum van een test kan niet in de toekomst liggen.", [nameof(Date)]);
    }
}

public class TestResultInput
{
    public int MemberId { get; set; }
    public decimal? DurationS { get; set; }
    public int? DistanceM { get; set; }
    public int? FtpWatts { get; set; }
    public string? FtpProtocolCode { get; set; }
    public string? FtpProtocolNote { get; set; }
    public decimal? WeightKg { get; set; }
    public int? AverageHeartRate { get; set; }
    public string? Notes { get; set; }
    public List<LactateStepInput> Steps { get; set; } = [];

    /// <summary>What is missing or can't be right for this type of test. Empty when all is well.</summary>
    public IEnumerable<string> Problems(string testTypeCode)
    {
        switch (testTypeCode)
        {
            case TestTypeCodes.Swim20Min:
                if (DurationS is null) yield return "vul de tijd in";
                if (DistanceM is null) yield return "vul de afstand in";
                break;
            case TestTypeCodes.Run3Km:
                if (DurationS is null) yield return "vul de tijd in";
                break;
            case TestTypeCodes.BikeFtp:
                if (FtpWatts is null) yield return "vul de FTP in";
                if (string.IsNullOrEmpty(FtpProtocolCode)) yield return "kies het protocol";
                break;
            case TestTypeCodes.RunLactate:
                if (Steps.Count < 2) yield return "vul minstens twee stappen in";
                if (Steps.Any(s => s.PaceSPerKm is null || s.LactateMmol is null)) yield return "elke stap heeft een tempo en een lactaatwaarde nodig";
                if (Steps.Any(s => s.PaceSPerKm is < 100 or > 1200)) yield return "kijk de tempo's na (minuten per km)";
                if (Steps.Any(s => s.LactateMmol is < 0 or > 40)) yield return "kijk de lactaatwaarden na (mmol/l)";
                if (Steps.Any(s => s.HeartRate is < 30 or > 250)) yield return "kijk de hartslagen na";
                if (Steps.Where(s => s.PaceSPerKm is not null).GroupBy(s => s.PaceSPerKm).Any(g => g.Count() > 1)) yield return "hetzelfde tempo staat er twee keer";
                break;
            default:
                yield return "onbekend type test";
                break;
        }
        if (DurationS is <= 0 or >= 36_000) yield return "kijk de tijd na";
        if (DistanceM is <= 0 or > 10_000) yield return "kijk de afstand na (in meter)";
        if (FtpWatts is < 20 or > 700) yield return "kijk de FTP na (in watt)";
        if (WeightKg is < 10 or > 200) yield return "kijk het gewicht na (in kg)";
        if (AverageHeartRate is < 30 or > 250) yield return "kijk de hartslag na";
        if (Notes?.Length > 2000) yield return "de opmerking is te lang";
        if (FtpProtocolNote?.Length > 200) yield return "de omschrijving van het protocol is te lang";
    }

    /// <summary>The time of a swimming test, filled in beforehand.</summary>
    public const int SwimTimeS = 20 * 60;

    /// <summary>True when nothing was filled in, so this member can be skipped.</summary>
    public bool IsEmpty(string testTypeCode) =>
        DistanceM is null && FtpWatts is null && WeightKg is null && AverageHeartRate is null && string.IsNullOrWhiteSpace(Notes)
        && (DurationS is null || (testTypeCode == TestTypeCodes.Swim20Min && DurationS == SwimTimeS))
        && Steps.All(s => s.IsEmpty);
}

public class LactateStepInput
{
    public int? PaceSPerKm { get; set; }
    public decimal? LactateMmol { get; set; }
    public int? HeartRate { get; set; }

    public bool IsEmpty => PaceSPerKm is null && LactateMmol is null && HeartRate is null;
}
