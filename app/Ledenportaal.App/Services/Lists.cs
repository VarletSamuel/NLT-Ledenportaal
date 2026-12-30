using Ledenportaal.Shared;

namespace Ledenportaal.App.Services;

/// <summary>The lists for dropdowns. Fetched once, and again after something in them changed.</summary>
public sealed class Lists
{
    private readonly ApiClient api;
    private Task<Lookups>? loading;

    public Lists(ApiClient api, SignInState signIn)
    {
        this.api = api;
        signIn.AuthenticationStateChanged += _ => Clear();  // another coach has other groups
    }

    public Task<Lookups> GetAsync() => loading is null or { IsFaulted: true } ? loading = api.GetAsync<Lookups>("/lookups") : loading;

    public void Clear() => loading = null;
}
