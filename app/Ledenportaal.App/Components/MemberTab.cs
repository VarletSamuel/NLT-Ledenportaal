using Ledenportaal.Shared;
using Microsoft.AspNetCore.Components;

namespace Ledenportaal.App.Components;

/// <summary>One of the tabs of a member's page.</summary>
public abstract class MemberTab : PortalPage
{
    [Parameter, EditorRequired] public MemberDossier Member { get; set; } = null!;
    [Parameter, EditorRequired] public Lookups Names { get; set; } = null!;

    /// <summary>Something was saved, so the page has to fetch the member again.</summary>
    [Parameter, EditorRequired] public EventCallback OnChanged { get; set; }
}
