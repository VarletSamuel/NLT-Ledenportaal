using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ledenportaal.Shared;

namespace Ledenportaal.App.Services;

/// <summary>Something the API refused, with a message that can be shown to the user.</summary>
public sealed class ApiException(string message, HttpStatusCode status) : Exception(message)
{
    public HttpStatusCode Status => status;
}

public sealed class ApiClient(HttpClient http)
{
    /// <summary>The session has ended, for example because the password was changed on another device.</summary>
    public event Action? SessionEnded;

    public async Task<T> GetAsync<T>(string path) => await ReadAsync<T>(await SendAsync(HttpMethod.Get, path, null));
    public async Task<T> PostAsync<T>(string path, object? body = null) => await ReadAsync<T>(await SendAsync(HttpMethod.Post, path, body));
    public async Task<byte[]> PostForFileAsync(string path, object body) => await (await SendAsync(HttpMethod.Post, path, body)).Content.ReadAsByteArrayAsync();
    public Task PostAsync(string path, object? body = null) => SendAsync(HttpMethod.Post, path, body);
    public Task PutAsync(string path, object body) => SendAsync(HttpMethod.Put, path, body);
    public Task DeleteAsync(string path) => SendAsync(HttpMethod.Delete, path, null);

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body)
    {
        using var request = new HttpRequestMessage(method, "api" + path);
        request.Headers.Add(ApiHeaders.Csrf, "1");
        request.Content = body switch { null => null, HttpContent content => content, _ => JsonContent.Create(body, body.GetType()) };

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request);
        }
        catch (HttpRequestException)
        {
            throw new ApiException("Geen verbinding met het ledenportaal. Kijk je internetverbinding na en probeer opnieuw.", 0);
        }

        if (response.IsSuccessStatusCode) return response;
        if (response.StatusCode == HttpStatusCode.Unauthorized) SessionEnded?.Invoke();
        throw new ApiException(await MessageAsync(response), response.StatusCode);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        // "Nothing" comes back as an empty answer.
        var content = await response.Content.ReadAsByteArrayAsync();
        return content.Length == 0 ? default! : JsonSerializer.Deserialize<T>(content, JsonSerializerOptions.Web)!;
    }

    private static async Task<string> MessageAsync(HttpResponseMessage response)
    {
        try
        {
            using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            if (problem.RootElement.TryGetProperty("detail", out var detail) && detail.GetString() is { Length: > 0 } message) return message;
        }
        catch (JsonException)
        {
            // Not from the API itself but from a proxy in between.
        }
        return response.StatusCode switch
        {
            HttpStatusCode.Forbidden => "Je hebt geen toegang tot dit onderdeel.",
            HttpStatusCode.RequestEntityTooLarge => "Dit bestand is te groot.",
            HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout =>
                "Het ledenportaal is even niet bereikbaar. Probeer het over een minuut opnieuw.",
            _ => "Er ging iets mis. Probeer het opnieuw.",
        };
    }
}
