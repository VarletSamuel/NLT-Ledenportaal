using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Ledenportaal.App.Components;

/// <summary>Text in a drawing. Razor gives the tag "text" another meaning, so it can't be written in a .razor file.</summary>
public sealed class SvgText : ComponentBase
{
    [Parameter, EditorRequired] public string Value { get; set; } = "";
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? Attributes { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "text");
        builder.AddMultipleAttributes(1, Attributes);
        builder.AddContent(2, Value);
        builder.CloseElement();
    }
}
