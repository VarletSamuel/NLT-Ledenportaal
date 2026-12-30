using System.ComponentModel.DataAnnotations;

namespace Ledenportaal.Shared;

// What the app sends to the API. The rules on these classes are checked in the form and again in the API.

public class LoginInput
{
    [Required(ErrorMessage = "Vul je e-mailadres in.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Vul je wachtwoord in.")]
    public string Password { get; set; } = "";
}

public class CodeInput
{
    [Required(ErrorMessage = "Vul de code in.")]
    public string Code { get; set; } = "";

    /// <summary>Don't ask for a code on this device for the next 30 days.</summary>
    public bool RememberDevice { get; set; }
}

public class ConfirmPasswordInput
{
    [Required(ErrorMessage = "Vul je wachtwoord in.")]
    public string Password { get; set; } = "";
}

public class ChangePasswordInput
{
    [Required(ErrorMessage = "Vul je huidige wachtwoord in.")]
    public string CurrentPassword { get; set; } = "";

    [Required(ErrorMessage = "Vul een nieuw wachtwoord in.")]
    [MinLength(PasswordRules.MinLength, ErrorMessage = "Kies een wachtwoord van minstens 12 tekens. Een korte zin werkt goed.")]
    public string NewPassword { get; set; } = "";

    [Compare(nameof(NewPassword), ErrorMessage = "De twee nieuwe wachtwoorden zijn niet gelijk.")]
    public string RepeatPassword { get; set; } = "";
}

public static class PasswordRules
{
    public const int MinLength = 12;
}

public class MemberInput : IValidatableObject
{
    [Required(ErrorMessage = "Vul een voornaam in.")]
    [StringLength(100, ErrorMessage = "De voornaam is te lang.")]
    public string FirstName { get; set; } = "";

    [Required(ErrorMessage = "Vul een achternaam in.")]
    [StringLength(100, ErrorMessage = "De achternaam is te lang.")]
    public string LastName { get; set; } = "";

    [Required(ErrorMessage = "Vul een geboortedatum in.")]
    public DateOnly? BirthDate { get; set; }

    [RegularExpression("m|v|x", ErrorMessage = "Kies een geslacht uit de lijst.")]
    public string? Gender { get; set; }

    [EmailAddress(ErrorMessage = "Dit is geen geldig e-mailadres.")]
    public string? Email { get; set; }

    [StringLength(50, ErrorMessage = "Het telefoonnummer is te lang.")]
    public string? Phone { get; set; }

    [Required(ErrorMessage = "Vul in sinds wanneer het lid bij de club is.")]
    public DateOnly? JoinedOn { get; set; }

    public DateOnly? LeftOn { get; set; }

    public DateOnly? ConsentDate { get; set; }

    [StringLength(200, ErrorMessage = "Hou het bij een naam.")]
    public string? ConsentGivenBy { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
        if (BirthDate > tomorrow || BirthDate < new DateOnly(1900, 1, 1))
            yield return new("Kijk de geboortedatum na.", [nameof(BirthDate)]);
        if (JoinedOn < BirthDate)
            yield return new("Een lid kan niet lid worden voor de geboorte.", [nameof(JoinedOn)]);
        if (LeftOn < JoinedOn)
            yield return new("De einddatum ligt voor de startdatum.", [nameof(LeftOn)]);
        if (ConsentDate > tomorrow)
            yield return new("De datum van de toestemming ligt in de toekomst.", [nameof(ConsentDate)]);
        if (ConsentDate is null != string.IsNullOrWhiteSpace(ConsentGivenBy))
            yield return new("Vul bij de toestemming zowel de datum als de naam in.", [nameof(ConsentGivenBy)]);
    }
}

public class GuardianInput
{
    [Required(ErrorMessage = "Vul een voornaam in.")]
    [StringLength(100, ErrorMessage = "De voornaam is te lang.")]
    public string FirstName { get; set; } = "";

    [Required(ErrorMessage = "Vul een achternaam in.")]
    [StringLength(100, ErrorMessage = "De achternaam is te lang.")]
    public string LastName { get; set; } = "";

    [EmailAddress(ErrorMessage = "Dit is geen geldig e-mailadres.")]
    public string? Email { get; set; }

    [StringLength(50, ErrorMessage = "Het telefoonnummer is te lang.")]
    public string? Phone { get; set; }

    [Required(ErrorMessage = "Kies de relatie met het lid.")]
    public string RelationCode { get; set; } = "mother";

    public bool ReceivesReports { get; set; } = true;
}

public class SeasonInput : IValidatableObject
{
    [Required(ErrorMessage = "Geef het seizoen een naam.")]
    [StringLength(50, ErrorMessage = "De naam is te lang.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Vul een startdatum in.")]
    public DateOnly? StartDate { get; set; }

    [Required(ErrorMessage = "Vul een einddatum in.")]
    public DateOnly? EndDate { get; set; }

    /// <summary>Copies groups, coaches and members from this season. Only when creating a season.</summary>
    public int? CopyFromSeasonId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (EndDate <= StartDate) yield return new("De einddatum moet na de startdatum liggen.", [nameof(EndDate)]);
    }
}

public class GroupInput
{
    [Required(ErrorMessage = "Geef de groep een naam.")]
    [StringLength(100, ErrorMessage = "De naam is te lang.")]
    public string Name { get; set; } = "";

    [StringLength(300, ErrorMessage = "De omschrijving is te lang.")]
    public string? Description { get; set; }

    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public class GroupCoachesInput
{
    public int SeasonId { get; set; }
    public List<int> UserIds { get; set; } = [];
}

public class GroupMembersInput
{
    public int SeasonId { get; set; }

    [Required(ErrorMessage = "Vul een startdatum in.")]
    public DateOnly? StartDate { get; set; }

    [MinLength(1, ErrorMessage = "Kies minstens één lid.")]
    public List<int> MemberIds { get; set; } = [];

    /// <summary>End the other current groups of these members the day before.</summary>
    public bool EndOtherGroups { get; set; }
}

public class MembershipDatesInput : IValidatableObject
{
    [Required(ErrorMessage = "Vul een startdatum in.")]
    public DateOnly? StartDate { get; set; }

    public DateOnly? EndDate { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (EndDate < StartDate) yield return new("De einddatum ligt voor de startdatum.", [nameof(EndDate)]);
    }
}

public class TrajectoryInput
{
    [Required(ErrorMessage = "Kies een traject.")]
    public string StageCode { get; set; } = "";

    [Required(ErrorMessage = "Kies een beslissing.")]
    public string DecisionCode { get; set; } = DecisionCodes.Start;

    [Required(ErrorMessage = "Vul een datum in.")]
    public DateOnly? Date { get; set; }

    [StringLength(2000, ErrorMessage = "Hou het bij 2000 tekens.")]
    public string? Reason { get; set; }
}

public class FeedbackInput
{
    [Required(ErrorMessage = "Vul een datum in.")]
    public DateOnly? Date { get; set; }

    public string? SportCode { get; set; }

    [Required(ErrorMessage = "Kies wie dit mag zien.")]
    [RegularExpression("head_coach|coaches|shared", ErrorMessage = "Kies wie dit mag zien.")]
    public string Visibility { get; set; } = FeedbackVisibility.Coaches;

    [Required(ErrorMessage = "Schrijf je feedback.")]
    [StringLength(4000, ErrorMessage = "Hou het bij 4000 tekens.")]
    public string Body { get; set; } = "";
}

public class CompetitionInput
{
    [Required(ErrorMessage = "Geef de wedstrijd een naam.")]
    [StringLength(200, ErrorMessage = "De naam is te lang.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Vul een datum in.")]
    public DateOnly? Date { get; set; }

    [Required(ErrorMessage = "Vul een plaats in.")]
    [StringLength(200, ErrorMessage = "De plaats is te lang.")]
    public string Location { get; set; } = "";

    [Required(ErrorMessage = "Kies een sport.")]
    public string SportCode { get; set; } = "triathlon";
}

public class ResultInput : IValidatableObject
{
    [Range(1, int.MaxValue, ErrorMessage = "Kies een lid.")]
    public int MemberId { get; set; }

    [StringLength(100, ErrorMessage = "De afstand of het onderdeel is te lang.")]
    public string? Event { get; set; }

    [StringLength(100, ErrorMessage = "De categorie is te lang.")]
    public string? Category { get; set; }

    [Required(ErrorMessage = "Kies een status.")]
    [RegularExpression("finished|dnf|dns|dsq", ErrorMessage = "Kies een status.")]
    public string Status { get; set; } = ResultStatus.Finished;

    public decimal? TotalS { get; set; }
    public decimal? SwimS { get; set; }
    public decimal? T1S { get; set; }
    public decimal? BikeS { get; set; }
    public decimal? T2S { get; set; }
    public decimal? RunS { get; set; }

    [Range(1, 100_000, ErrorMessage = "Kijk de plaats in de uitslag na.")]
    public int? OverallRank { get; set; }

    [Range(1, 100_000, ErrorMessage = "Kijk de plaats in de categorie na.")]
    public int? CategoryRank { get; set; }

    [StringLength(1000, ErrorMessage = "Hou het bij 1000 tekens.")]
    public string? Notes { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        decimal?[] parts = [SwimS, T1S, BikeS, T2S, RunS];
        if (parts.Append(TotalS).Any(t => t is <= 0 or >= 360_000))
            yield return new("Kijk de tijden na.");
        else if (TotalS is { } total && parts.Sum() > total + 1)
            yield return new("De tussentijden zijn samen langer dan de totale tijd.", [nameof(TotalS)]);
        if (Status == ResultStatus.Finished && TotalS is null && OverallRank is null && CategoryRank is null)
            yield return new("Vul een tijd of een plaats in.", [nameof(TotalS)]);
    }
}

public class ReportInput : IValidatableObject
{
    [Required(ErrorMessage = "Kies een begindatum.")]
    public DateOnly? PeriodStart { get; set; }

    [Required(ErrorMessage = "Kies een einddatum.")]
    public DateOnly? PeriodEnd { get; set; }

    public bool IncludeTests { get; set; } = true;
    public bool IncludeCompetitions { get; set; } = true;
    public bool IncludeTrajectory { get; set; } = true;
    public bool IncludeFeedback { get; set; } = true;

    [StringLength(3000, ErrorMessage = "Hou het bij 3000 tekens.")]
    public string? Message { get; set; }

    /// <summary>Kept with the report. Not needed for a preview.</summary>
    public List<string> Recipients { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (PeriodEnd < PeriodStart) yield return new("De einddatum ligt voor de begindatum.", [nameof(PeriodEnd)]);
    }
}

public class MailTemplateInput
{
    [Required(ErrorMessage = "Vul een onderwerp in.")]
    [StringLength(200, ErrorMessage = "Het onderwerp is te lang.")]
    public string Subject { get; set; } = "";

    [Required(ErrorMessage = "Vul een tekst in.")]
    [StringLength(1400, ErrorMessage = "Hou de tekst bij 1400 tekens, anders openen sommige mailprogramma's hem niet.")]
    public string Body { get; set; } = "";
}

public class UserInput
{
    [Required(ErrorMessage = "Vul een voornaam in.")]
    [StringLength(100, ErrorMessage = "De voornaam is te lang.")]
    public string FirstName { get; set; } = "";

    [Required(ErrorMessage = "Vul een achternaam in.")]
    [StringLength(100, ErrorMessage = "De achternaam is te lang.")]
    public string LastName { get; set; } = "";

    [Required(ErrorMessage = "Vul een e-mailadres in.")]
    [EmailAddress(ErrorMessage = "Dit is geen geldig e-mailadres.")]
    public string Email { get; set; } = "";

    [MinLength(1, ErrorMessage = "Kies minstens één rol.")]
    public List<string> Roles { get; set; } = [];

    public bool IsActive { get; set; } = true;
}

public class RemoveMemberInput
{
    /// <summary>The full name, typed again. A removal can't be undone.</summary>
    [Required(ErrorMessage = "Typ de volledige naam om te bevestigen.")]
    public string ConfirmName { get; set; } = "";
}

/// <summary>One line of an import file.</summary>
public class ImportMember : MemberInput
{
    public string? GroupName { get; set; }
    public List<GuardianInput> Guardians { get; set; } = [];
}

public class ImportInput
{
    public List<ImportMember> Members { get; set; } = [];
}
