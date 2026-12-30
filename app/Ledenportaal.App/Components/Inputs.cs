using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;

namespace Ledenportaal.App.Components;

/// <summary>A text field where empty means "not filled in".</summary>
public sealed class TextInput : InputText
{
    protected override bool TryParseValueFromString(string? value, out string? result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        (result, validationErrorMessage) = (string.IsNullOrWhiteSpace(value) ? null : value, null);
        return true;
    }
}

public sealed class TextAreaInput : InputTextArea
{
    protected override bool TryParseValueFromString(string? value, out string? result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        (result, validationErrorMessage) = (string.IsNullOrWhiteSpace(value) ? null : value, null);
        return true;
    }
}

/// <summary>A field for a number or a time, with the number pad on a phone. Browsers disagree about commas in type="number".</summary>
public abstract class ParsedInput<T> : InputBase<T?> where T : struct
{
    protected abstract string Example { get; }
    protected abstract bool TryParse(string text, out T value);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "input");
        builder.AddMultipleAttributes(1, AdditionalAttributes);
        builder.AddAttribute(2, "type", "text");
        builder.AddAttribute(3, "inputmode", "decimal");
        builder.AddAttribute(4, "autocomplete", "off");
        builder.AddAttribute(5, "class", $"number {CssClass}");
        builder.AddAttribute(6, "value", CurrentValueAsString);
        builder.AddAttribute(7, "onchange", EventCallback.Factory.CreateBinder<string?>(this, v => CurrentValueAsString = v, CurrentValueAsString));
        builder.SetUpdatesAttributeName("value");
        builder.CloseElement();
    }

    protected override bool TryParseValueFromString(string? value, out T? result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        (result, validationErrorMessage) = (null, null);
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (TryParse(value.Trim(), out var parsed))
        {
            result = parsed;
            return true;
        }
        validationErrorMessage = $"Vul dit in zoals {Example}.";
        return false;
    }
}

/// <summary>A time such as 12:15. Typing 1215 works too, because a phone's number pad has no colon.</summary>
public sealed class DurationInput : ParsedInput<decimal>
{
    protected override string Example => "12:15 of 1:02:03";
    protected override bool TryParse(string text, out decimal value) => Formats.TryParseDuration(text, out value);
    protected override string FormatValueAsString(decimal? value) => value is { } seconds ? Formats.Duration(seconds) : "";
}

/// <summary>A pace per kilometre, in whole seconds.</summary>
public sealed class PaceInput : ParsedInput<int>
{
    protected override string Example => "5:20";
    protected override string FormatValueAsString(int? value) => value is { } seconds ? Formats.Duration(seconds) : "";
    protected override bool TryParse(string text, out int value)
    {
        var isTime = Formats.TryParseDuration(text, out var seconds) && seconds == decimal.Truncate(seconds);
        value = isTime ? (int)seconds : 0;
        return isTime;
    }
}

public sealed class DecimalInput : ParsedInput<decimal>
{
    protected override string Example => "51,6";
    protected override bool TryParse(string text, out decimal value) => Formats.TryParseNumber(text, out value);
    protected override string FormatValueAsString(decimal? value) => value?.ToString("0.##", Formats.Dutch) ?? "";
}

public sealed class WholeNumberInput : ParsedInput<int>
{
    protected override string Example => "180";
    protected override bool TryParse(string text, out int value) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
