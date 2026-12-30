using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Ledenportaal.Shared;
using Microsoft.VisualBasic.FileIO;

namespace Ledenportaal.Api.Features;

/// <summary>One member from the file. Notes are for information; with an error the line can't be imported.</summary>
internal sealed record MemberFileLine(int LineNo, ImportMember Member, List<string> Errors, List<string> Notes);

/// <summary>
/// Reads a member list saved as CSV by Excel, SportEasy or another program. The columns are recognised by their
/// title, in Dutch, French or English, so their order doesn't matter.
/// </summary>
internal static partial class MemberFile
{
    private enum Field { FirstName, LastName, BirthDate, Gender, Email, Phone, JoinedOn, Group, Relation }

    private static readonly Dictionary<string, Field> Titles = new()
    {
        ["voornaam"] = Field.FirstName, ["firstname"] = Field.FirstName, ["prenom"] = Field.FirstName,
        ["achternaam"] = Field.LastName, ["familienaam"] = Field.LastName, ["naam"] = Field.LastName, ["lastname"] = Field.LastName,
        ["surname"] = Field.LastName, ["nom"] = Field.LastName,
        ["geboortedatum"] = Field.BirthDate, ["birthdate"] = Field.BirthDate, ["dateofbirth"] = Field.BirthDate, ["birthday"] = Field.BirthDate,
        ["datedenaissance"] = Field.BirthDate,
        ["geslacht"] = Field.Gender, ["gender"] = Field.Gender, ["sexe"] = Field.Gender, ["sex"] = Field.Gender,
        ["email"] = Field.Email, ["emailadres"] = Field.Email, ["emailaddress"] = Field.Email, ["mail"] = Field.Email, ["adressemail"] = Field.Email,
        ["telefoon"] = Field.Phone, ["telefoonnummer"] = Field.Phone, ["gsm"] = Field.Phone, ["gsmnummer"] = Field.Phone, ["phone"] = Field.Phone,
        ["phonenumber"] = Field.Phone, ["mobile"] = Field.Phone, ["telephone"] = Field.Phone, ["portable"] = Field.Phone,
        ["lidsinds"] = Field.JoinedOn, ["membersince"] = Field.JoinedOn, ["membredepuis"] = Field.JoinedOn, ["inschrijvingsdatum"] = Field.JoinedOn,
        ["groep"] = Field.Group, ["ploeg"] = Field.Group, ["team"] = Field.Group, ["group"] = Field.Group, ["equipe"] = Field.Group, ["groupe"] = Field.Group,
        ["relatie"] = Field.Relation, ["relation"] = Field.Relation,
    };

    private static readonly Dictionary<string, string> Genders = new()
    {
        ["m"] = "m", ["man"] = "m", ["jongen"] = "m", ["male"] = "m", ["homme"] = "m", ["h"] = "m", ["masculin"] = "m",
        ["v"] = "v", ["vrouw"] = "v", ["meisje"] = "v", ["f"] = "v", ["female"] = "v", ["femme"] = "v", ["feminin"] = "v",
        ["x"] = "x",
    };

    private static readonly Dictionary<string, string> Relations = new()
    {
        ["moeder"] = "mother", ["mama"] = "mother", ["mother"] = "mother", ["mere"] = "mother",
        ["vader"] = "father", ["papa"] = "father", ["father"] = "father", ["pere"] = "father",
        ["plusouder"] = "step_parent", ["voogd"] = "guardian", ["guardian"] = "guardian", ["tuteur"] = "guardian",
    };

    /// <summary>The members, the titles of columns that mean nothing to the portal, and what is wrong with the file as a whole.</summary>
    public static (List<MemberFileLine> Lines, string[] Ignored, string? Problem) Read(byte[] file)
    {
        var text = Decode(file);
        var firstLine = text.Split('\n', 2)[0];
        var delimiter = new[] { ";", ",", "\t" }.MaxBy(d => firstLine.Split(d).Length)!;
        using var parser = new TextFieldParser(new StringReader(text)) { Delimiters = [delimiter] };
        try
        {
            var titles = parser.ReadFields();
            if (titles is null) return ([], [], "Dit bestand is leeg.");

            // Parent is 0 for the member, 1 or 2 for a parent.
            var columns = titles.Select(Recognise).ToList();
            if (!columns.Contains((0, Field.FirstName)) || !columns.Contains((0, Field.LastName)) || !columns.Contains((0, Field.BirthDate)))
                return ([], [], "De eerste regel moet de titels Voornaam, Achternaam en Geboortedatum bevatten. Bewaar het bestand als CSV.");

            var lines = new List<MemberFileLine>();
            while (!parser.EndOfData)
            {
                var lineNo = (int)parser.LineNumber;
                var values = parser.ReadFields()!;
                if (values.All(string.IsNullOrWhiteSpace)) continue;
                lines.Add(ReadLine(lineNo, columns, values));
            }
            return (lines, [.. titles.Where((title, i) => columns[i] is null && title.Length > 0)], null);
        }
        catch (MalformedLineException)
        {
            return ([], [], $"Regel {parser.ErrorLineNumber} kan niet gelezen worden. Kijk de aanhalingstekens na.");
        }
    }

    private static MemberFileLine ReadLine(int lineNo, List<(int Parent, Field Field)?> columns, string[] values)
    {
        var (errors, notes) = (new List<string>(), new List<string>());
        string? Value(int parent, Field field)
        {
            var index = columns.IndexOf((parent, field));
            return index >= 0 && index < values.Length && values[index].Trim() is { Length: > 0 } value ? value : null;
        }
        DateOnly? Date(Field field, string name)
        {
            if (Value(0, field) is not { } value) return null;
            // Two-digit years are refused: "12" can be 1912 or 2012.
            if (DateOnly.TryParseExact(value.Split(' ', 'T')[0], ["d/M/yyyy", "d-M-yyyy", "d.M.yyyy", "yyyy-M-d", "yyyy/M/d"],
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date;
            errors.Add($"De {name} \"{value}\" kan niet gelezen worden. Gebruik dag/maand/jaar, zoals 31/12/2015.");
            return null;
        }

        var member = new ImportMember
        {
            FirstName = Value(0, Field.FirstName) ?? "", LastName = Value(0, Field.LastName) ?? "",
            BirthDate = Date(Field.BirthDate, "geboortedatum"), JoinedOn = Date(Field.JoinedOn, "datum bij \"lid sinds\""),
            Email = Value(0, Field.Email), Phone = Value(0, Field.Phone), GroupName = Value(0, Field.Group),
        };
        if (Value(0, Field.Gender) is { } gender)
        {
            if (Genders.TryGetValue(Simplify(gender), out var code)) member.Gender = code;
            else notes.Add($"Het geslacht \"{gender}\" is niet herkend en blijft leeg.");
        }

        foreach (var parent in new[] { 1, 2 })
        {
            var (first, last, email, phone) = (Value(parent, Field.FirstName), Value(parent, Field.LastName), Value(parent, Field.Email), Value(parent, Field.Phone));
            if (first is null && last is null && email is null && phone is null) continue;
            if (first is null || last is null) notes.Add($"De naam van ouder {parent} is niet volledig. Vul die later aan bij het lid.");
            member.Guardians.Add(new GuardianInput
            {
                FirstName = first ?? "Ouder", LastName = last ?? member.LastName, Email = email, Phone = phone,
                RelationCode = Relations.GetValueOrDefault(Simplify(Value(parent, Field.Relation) ?? ""), "other"),
            });
        }
        return new(lineNo, member, errors, notes);
    }

    /// <summary>"E-mail ouder 1" is the e-mail address of the first parent. Null if the title is unknown.</summary>
    private static (int Parent, Field Field)? Recognise(string title)
    {
        var name = Simplify(title);
        var parent = 0;
        if (ParentTitle().Match(name) is { Success: true } match)
        {
            parent = match.Groups[1].Value == "2" ? 2 : 1;
            name = name.Remove(match.Index, match.Length);
        }
        return Titles.TryGetValue(name, out var field) ? (parent, field) : null;
    }

    [GeneratedRegex("(?:ouder|voogd|parent|guardian|tuteur)([12]?)")]
    private static partial Regex ParentTitle();

    /// <summary>Only small letters and digits: "Prénom" becomes "prenom" and "E-mail" becomes "email".</summary>
    private static string Simplify(string text) =>
        string.Concat(text.Normalize(NormalizationForm.FormD).Where(char.IsAsciiLetterOrDigit)).ToLowerInvariant();

    /// <summary>Excel saves CSV files as UTF-8 or in the older Windows encoding.</summary>
    private static string Decode(byte[] file)
    {
        try
        {
            using var reader = new StreamReader(new MemoryStream(file), new UTF8Encoding(false, throwOnInvalidBytes: true));
            return reader.ReadToEnd();
        }
        catch (DecoderFallbackException)
        {
            return CodePagesEncodingProvider.Instance.GetEncoding(1252)!.GetString(file);
        }
    }
}
