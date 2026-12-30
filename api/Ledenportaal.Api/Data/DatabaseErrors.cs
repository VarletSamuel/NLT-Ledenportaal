using Ledenportaal.Api.Security;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ledenportaal.Api.Data;

/// <summary>
/// Turns a broken rule of the database into a message for the user. The endpoints check most rules first; this is for
/// what slips through, such as two people adding the same member at the same moment.
/// </summary>
public sealed class DatabaseErrors : IExceptionHandler
{
    private static readonly Dictionary<string, string> Messages = new()
    {
        ["members_unique_person"] = "Er is al een lid met deze naam en geboortedatum.",
        ["seasons_name_key"] = "Er is al een seizoen met deze naam.",
        ["seasons_no_overlap"] = "Deze periode overlapt met een ander seizoen.",
        ["groups_name_key"] = "Er is al een groep met deze naam.",
        ["group_memberships_no_overlap"] = "Dit lid zit in die periode al in deze groep.",
        ["tests_one_per_day"] = "Deze test is op die datum al ingevuld voor dit lid.",
        ["competitions_unique"] = "Deze wedstrijd staat er al op die datum.",
        ["competition_results_unique"] = "Dit lid heeft al een resultaat voor dit onderdeel van de wedstrijd.",
        ["users_normalized_email_key"] = "Er is al een account met dit e-mailadres.",
    };

    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        var error = exception as PostgresException ?? exception.InnerException as PostgresException;
        var answer = exception switch
        {
            BadHttpRequestException bad => TypedResults.Problem("De gegevens konden niet gelezen worden.", statusCode: bad.StatusCode),
            DbUpdateConcurrencyException => Answers.Conflict("Iemand anders heeft dit net gewijzigd of verwijderd. Laad de pagina opnieuw."),
            _ when error?.ConstraintName is { } rule && Messages.TryGetValue(rule, out var message) => Answers.Conflict(message),
            _ => error?.SqlState switch
            {
                PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ExclusionViolation => Answers.Conflict("Dit staat er al."),
                PostgresErrorCodes.ForeignKeyViolation => Answers.Conflict("Dit hangt samen met iets dat niet (meer) bestaat of nog gebruikt wordt. Laad de pagina opnieuw."),
                PostgresErrorCodes.CheckViolation or PostgresErrorCodes.NumericValueOutOfRange => Answers.Invalid("Een van de waarden kan niet kloppen. Kijk ze na."),
                _ => null,
            },
        };
        if (answer is null) return false;  // unexpected: it goes to the log, and the user gets a general message

        await answer.ExecuteAsync(http);
        return true;
    }
}
