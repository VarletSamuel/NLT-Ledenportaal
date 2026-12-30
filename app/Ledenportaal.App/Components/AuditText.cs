using System.Globalization;
using System.Text.Json;
using Ledenportaal.Shared;

namespace Ledenportaal.App.Components;

/// <summary>Turns the lines of the audit log into Dutch.</summary>
public static class AuditText
{
    /// <summary>The actions that can be chosen in the filter.</summary>
    public static readonly (string Code, string Name)[] Actions =
    [
        ("create", "Toegevoegd"), ("update", "Gewijzigd"), ("delete", "Verwijderd"), ("removed", "Lid volledig gewist"), ("export", "Gegevens gedownload"),
        ("login", "Ingelogd"), ("login_failed", "Verkeerd wachtwoord of verkeerde code"), ("login_locked", "Even geblokkeerd na te veel pogingen"),
        ("password_changed", "Wachtwoord gewijzigd"), ("password_reset", "Tijdelijk wachtwoord gemaakt"), ("two_factor_enabled", "Telefoon gekoppeld"),
        ("two_factor_reset", "Telefoon ontkoppeld"), ("recovery_codes_replaced", "Nieuwe herstelcodes"),
    ];

    private static readonly Dictionary<string, string> Entities = new()
    {
        ["members"] = "Lid", ["guardians"] = "Ouder", ["member_guardians"] = "Ouder bij een lid", ["seasons"] = "Seizoen", ["groups"] = "Groep",
        ["group_coaches"] = "Trainer van een groep", ["group_memberships"] = "Lid in een groep", ["tests"] = "Test", ["lactate_steps"] = "Lactaatstappen",
        ["competitions"] = "Wedstrijd", ["competition_results"] = "Wedstrijdresultaat", ["trajectory_steps"] = "Traject", ["feedback"] = "Feedback",
        ["reports"] = "Rapport", ["settings"] = "Standaardtekst", ["users"] = "Gebruiker",
    };

    private static readonly Dictionary<string, string> Fields = new()
    {
        ["first_name"] = "Voornaam", ["last_name"] = "Achternaam", ["birth_date"] = "Geboortedatum", ["gender"] = "Geslacht", ["email"] = "E-mail", ["phone"] = "Telefoon",
        ["joined_on"] = "Lid sinds", ["left_on"] = "Gestopt op", ["consent_date"] = "Toestemming op", ["consent_given_by"] = "Toestemming door",
        ["relation_code"] = "Relatie", ["receives_reports"] = "Krijgt rapporten", ["name"] = "Naam", ["description"] = "Omschrijving", ["sort_order"] = "Volgorde",
        ["is_active"] = "Actief", ["start_date"] = "Van", ["end_date"] = "Tot", ["group_id"] = "Groep nr.", ["season_id"] = "Seizoen nr.", ["member_id"] = "Lid nr.",
        ["guardian_id"] = "Ouder nr.", ["user_id"] = "Gebruiker nr.", ["coach_id"] = "Trainer nr.", ["author_id"] = "Auteur nr.", ["competition_id"] = "Wedstrijd nr.",
        ["created_by"] = "Ingevuld door nr.", ["decided_by"] = "Beslist door nr.", ["created_at"] = "Ingevuld op",
        ["test_type_code"] = "Test", ["test_date"] = "Datum", ["location"] = "Plaats", ["weather"] = "Weer", ["notes"] = "Opmerking", ["duration_s"] = "Tijd (s)",
        ["distance_m"] = "Afstand (m)", ["ftp_watts"] = "FTP (W)", ["ftp_protocol_code"] = "Protocol", ["ftp_protocol_note"] = "Omschrijving protocol",
        ["weight_kg"] = "Gewicht (kg)", ["average_heart_rate"] = "Hartslag", ["steps"] = "Stappen", ["competition_date"] = "Datum", ["sport_code"] = "Sport",
        ["event"] = "Onderdeel", ["category"] = "Categorie", ["status"] = "Status", ["total_s"] = "Totale tijd (s)", ["swim_s"] = "Zwemmen (s)", ["t1_s"] = "Wissel 1 (s)",
        ["bike_s"] = "Fietsen (s)", ["t2_s"] = "Wissel 2 (s)", ["run_s"] = "Lopen (s)", ["overall_rank"] = "Plaats algemeen", ["category_rank"] = "Plaats categorie",
        ["feedback_date"] = "Datum", ["visibility"] = "Zichtbaar voor", ["body"] = "Tekst", ["stage_code"] = "Traject", ["decision_code"] = "Beslissing",
        ["decision_date"] = "Datum", ["reason"] = "Reden", ["period_start"] = "Van", ["period_end"] = "Tot", ["file_name"] = "Bestand", ["recipients"] = "Klaargezet voor",
        ["subject"] = "Onderwerp", ["roles"] = "Rollen",
    };

    public static string Action(string code) => Actions.FirstOrDefault(a => a.Code == code).Name ?? code;
    public static string Entity(string table) => Entities.GetValueOrDefault(table, table);

    /// <summary>One line per field: "Gewicht (kg): 51,6 wordt 52", or just the value for something that was deleted.</summary>
    public static string Details(string? json, string action)
    {
        if (json is null) return "";
        using var details = JsonDocument.Parse(json);
        return string.Join("\n", details.RootElement.EnumerateObject().Select(field =>
        {
            var isChange = action == "update" && field.Value is { ValueKind: JsonValueKind.Array } pair && pair.GetArrayLength() == 2;
            var text = isChange ? $"{Text(field.Value[0])} wordt {Text(field.Value[1])}" : Text(field.Value);
            return isChange && Text(field.Value[0]) == Text(field.Value[1]) ? null : $"{Fields.GetValueOrDefault(field.Name, field.Name)}: {text}";
        }).OfType<string>());
    }

    private static string Text(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null => "leeg",
        JsonValueKind.True => "ja",
        JsonValueKind.False => "nee",
        JsonValueKind.Array => string.Join("; ", value.EnumerateArray().Select(Text)),
        JsonValueKind.Number => value.GetDecimal().ToString(Formats.Dutch),
        _ => DateOnly.TryParseExact(value.ToString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? Formats.Date(date) : value.ToString(),
    };
}
