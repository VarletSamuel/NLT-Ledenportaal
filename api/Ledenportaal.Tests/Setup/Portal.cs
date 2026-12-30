using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ledenportaal.Api.Data;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ledenportaal.Tests.Setup;

/// <summary>The whole API, running on its own copy of the fictional club.</summary>
public class Portal(Database database) : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Admin = "beheer@example.com", HeadCoach = "hoofdtrainer@example.com";
    public const string Els = "els@example.com", Sara = "sara@example.com", Koen = "koen@example.com";
    public const string Password = "zwem-fiets-loop";

    public string DatabaseName { get; private set; } = "";

    /// <summary>Settings that differ from the usual ones for the tests.</summary>
    protected virtual Dictionary<string, string> Settings => [];
    protected virtual bool EmptyDatabase => false;

    public virtual async ValueTask InitializeAsync()
    {
        DatabaseName = await database.CreateAsync(EmptyDatabase);
        if (EmptyDatabase) Assert.Equal(0, (await database.DeployAsync(DatabaseName, testData: false)).ExitCode);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var settings = new Dictionary<string, string>
        {
            ["ConnectionStrings:Database"] = database.ApiConnection(DatabaseName),
            ["Security:RequireTwoFactor"] = "false", ["Security:Https"] = "false", ["Security:LoginAttempts"] = "10000",
        };
        foreach (var (key, value) in settings.Concat(Settings)) builder.UseSetting(key, value);
        builder.ConfigureLogging(logging => logging.ClearProviders());
        // Check on every request whether a session is still valid, instead of once a minute.
        builder.ConfigureTestServices(services => services.Configure<SecurityStampValidatorOptions>(stamp => stamp.ValidationInterval = TimeSpan.Zero));
    }

    public Task<string> SqlAsync(string sql) => database.SqlAsync(DatabaseName, sql);

    public PortalClient NewClient()
    {
        var http = CreateClient(new() { AllowAutoRedirect = false });
        http.DefaultRequestHeaders.Add(ApiHeaders.Csrf, "1");
        return new(http);
    }

    public async Task<PortalClient> LoginAsync(string email, string password = Password)
    {
        var client = NewClient();
        var result = await client.PostAsync<LoginResult>("/auth/login", new LoginInput { Email = email, Password = password });
        Assert.Equal(LoginStep.Done, result.Step);
        return client;
    }

    public async Task<T> WithDatabaseAsync<T>(Func<AppDb, Task<T>> work)
    {
        await using var scope = Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<AppDb>());
    }
}

public sealed class PortalClient(HttpClient http)
{
    public HttpClient Http => http;

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null) =>
        http.SendAsync(new HttpRequestMessage(method, "/api" + path)
        {
            Content = body switch { null => null, HttpContent content => content, _ => JsonContent.Create(body, body.GetType()) },
        });

    public Task<T> GetAsync<T>(string path) => ReadAsync<T>(HttpMethod.Get, path, null);
    public Task<T> PostAsync<T>(string path, object? body = null) => ReadAsync<T>(HttpMethod.Post, path, body);

    public async Task<byte[]> BytesAsync(HttpMethod method, string path, object? body = null) =>
        await (await SucceedAsync(method, path, body)).Content.ReadAsByteArrayAsync();

    public Task PostAsync(string path, object? body = null) => SucceedAsync(HttpMethod.Post, path, body);
    public Task PutAsync(string path, object? body = null) => SucceedAsync(HttpMethod.Put, path, body);
    public Task DeleteAsync(string path) => SucceedAsync(HttpMethod.Delete, path, null);

    /// <summary>Expects the API to say no, and gives the message for the user.</summary>
    public async Task<string> RefusedAsync(HttpStatusCode expected, HttpMethod method, string path, object? body = null)
    {
        var response = await SendAsync(method, path, body);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"{method} {path}: {(int)response.StatusCode} instead of {(int)expected}. {text}");
        return JsonDocument.Parse(text).RootElement.TryGetProperty("detail", out var detail) ? detail.GetString()! : "";
    }

    private async Task<T> ReadAsync<T>(HttpMethod method, string path, object? body) =>
        (await (await SucceedAsync(method, path, body)).Content.ReadFromJsonAsync<T>())!;

    private async Task<HttpResponseMessage> SucceedAsync(HttpMethod method, string path, object? body)
    {
        var response = await SendAsync(method, path, body);
        Assert.True(response.IsSuccessStatusCode, $"{method} {path}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return response;
    }

    // -------------------------------------------------------- shortcuts

    public async Task<MemberListItem> FindAsync(string name) => (await GetAsync<MemberListItem[]>("/members")).Single(m => m.Name == name);
    public async Task<MemberDossier> DossierAsync(string name) => await GetAsync<MemberDossier>($"/members/{(await FindAsync(name)).Id}");
    public Task<MemberDossier> DossierAsync(int id) => GetAsync<MemberDossier>($"/members/{id}");
    public Task<Lookups> LookupsAsync() => GetAsync<Lookups>("/lookups");

    public async Task<GroupItem> GroupAsync(string name)
    {
        var season = (await LookupsAsync()).CurrentSeasonId;
        return (await GetAsync<GroupItem[]>($"/groups?seasonId={season}")).Single(g => g.Name == name);
    }
}
