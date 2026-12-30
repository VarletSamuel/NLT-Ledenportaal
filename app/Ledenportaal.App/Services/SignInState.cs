using System.Security.Claims;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Components.Authorization;

namespace Ledenportaal.App.Services;

/// <summary>Who is signed in. Only decides what the app shows: the API checks the rights itself on every request.</summary>
public sealed class SignInState : AuthenticationStateProvider
{
    private readonly ApiClient api;
    private bool isLoaded;

    public SignInState(ApiClient api)
    {
        this.api = api;
        api.SessionEnded += () => Change(null);
    }

    public Me? Me { get; private set; }

    /// <summary>Why it isn't known who is signed in, such as a lost connection.</summary>
    public string? Problem { get; private set; }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        if (!isLoaded) await LoadAsync();
        return State();
    }

    /// <summary>After signing in or out, or after a change to one's own account.</summary>
    public async Task RefreshAsync()
    {
        await LoadAsync();
        Change(Me);
    }

    public async Task SignOutAsync()
    {
        await api.PostAsync("/auth/logout");
        Change(null);
    }

    private async Task LoadAsync()
    {
        try
        {
            (Me, Problem) = (await api.GetAsync<Me?>("/auth/me"), null);
        }
        catch (ApiException e)
        {
            (Me, Problem) = (null, e.Message);
        }
        isLoaded = true;
    }

    private void Change(Me? me)
    {
        Me = me;
        NotifyAuthenticationStateChanged(Task.FromResult(State()));
    }

    // Someone with a temporary password only gets to see the login page, which asks for a new one.
    private AuthenticationState State() => new(new ClaimsPrincipal(Me is null or { MustChangePassword: true }
        ? new ClaimsIdentity()
        : new ClaimsIdentity([new(ClaimTypes.Name, Me.Name), .. Me.Roles.Select(r => new Claim(ClaimTypes.Role, r))], "portal")));
}
