using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Ledenportaal.Api.Security;

/// <summary>Answers that all endpoints give in the same way. The app shows the text to the user.</summary>
public static class Answers
{
    public static ProblemHttpResult NotFound(string message = "Niet gevonden, of je hebt er geen toegang toe.") =>
        TypedResults.Problem(message, statusCode: StatusCodes.Status404NotFound);

    public static ProblemHttpResult Forbidden(string message) =>
        TypedResults.Problem(message, statusCode: StatusCodes.Status403Forbidden);

    public static ProblemHttpResult Invalid(string message) =>
        TypedResults.Problem(message, statusCode: StatusCodes.Status400BadRequest);

    public static ProblemHttpResult Conflict(string message) =>
        TypedResults.Problem(message, statusCode: StatusCodes.Status409Conflict);
}

public static class Requests
{
    /// <summary>Checks a coach's access before anything under /members/{memberId} runs. Unknown and forbidden look the same.</summary>
    public static async ValueTask<object?> RequireMemberAccess(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var access = context.HttpContext.RequestServices.GetRequiredService<MemberAccess>();
        var memberId = int.Parse((string)context.HttpContext.GetRouteValue("memberId")!);
        return await access.CanSeeAsync(memberId) ? await next(context) : Answers.NotFound();
    }

    /// <summary>Cleans up the text fields of what the app sent, and checks the rules in Ledenportaal.Shared.</summary>
    public static async ValueTask<object?> CleanAndValidate(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        foreach (var input in context.Arguments.Where(a => a?.GetType().Assembly == typeof(MemberInput).Assembly))
        {
            Clean(input!);
            var messages = Validate(input!);
            if (messages.Count > 0) return Answers.Invalid(string.Join("\n", messages));
        }
        return await next(context);
    }

    internal static List<string> Validate(object input)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(input, new ValidationContext(input), results, validateAllProperties: true);
        return results.Select(r => r.ErrorMessage ?? "Kijk de ingevulde gegevens na.").Distinct().ToList();
    }

    /// <summary>Removes spaces around text, and turns an empty optional field into "not filled in". Passwords stay as typed.</summary>
    internal static void Clean(object input)
    {
        foreach (var property in input.GetType().GetProperties().Where(p => p.CanRead && p.CanWrite))
        {
            var value = property.GetValue(input);
            if (value is string text)
            {
                if (property.Name.EndsWith("Password")) continue;
                text = text.Trim();
                property.SetValue(input, text.Length == 0 && IsOptional(property) ? null : text);
            }
            else if (value is IList list and not Array)
            {
                foreach (var item in list)
                    if (item?.GetType().Assembly == typeof(MemberInput).Assembly) Clean(item);
            }
        }
    }

    private static bool IsOptional(PropertyInfo property) =>
        new NullabilityInfoContext().Create(property).WriteState == NullabilityState.Nullable;
}
