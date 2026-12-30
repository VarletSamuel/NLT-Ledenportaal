using Ledenportaal.App.Services;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Components;

namespace Ledenportaal.App.Components;

/// <summary>What every page needs.</summary>
public abstract class PortalPage : ComponentBase
{
    [Inject] protected ApiClient Api { get; set; } = null!;
    [Inject] protected Lists Lists { get; set; } = null!;
    [Inject] protected Toasts Toasts { get; set; } = null!;
    [Inject] protected SignInState SignIn { get; set; } = null!;
    [Inject] protected NavigationManager Navigation { get; set; } = null!;

    protected static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    /// <summary>The head coach and admins can change and delete.</summary>
    protected bool IsManager => SignIn.Me is { IsManager: true };

    protected bool Busy { get; private set; }

    /// <summary>Does something that the API can refuse. Shows what happened, and ignores a second click in the meantime.</summary>
    protected async Task<bool> TryAsync(Func<Task> work, string? done = null)
    {
        if (Busy) return false;
        Busy = true;
        try
        {
            await work();
            if (done is not null) Toasts.Done(done);
            return true;
        }
        catch (ApiException e)
        {
            Toasts.Error(e.Message);
            return false;
        }
        finally
        {
            Busy = false;
        }
    }
}
