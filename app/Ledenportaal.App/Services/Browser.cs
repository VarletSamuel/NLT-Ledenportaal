using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Ledenportaal.App.Services;

/// <summary>What only the browser can do. The other side is wwwroot/js/app.js.</summary>
public sealed class Browser(IJSRuntime js)
{
    public ValueTask ShowDialogAsync(ElementReference dialog) => js.InvokeVoidAsync("portal.showDialog", dialog);
    public ValueTask ShowActiveTabAsync() => js.InvokeVoidAsync("portal.showActiveTab");
    public ValueTask WatchWidthAsync<T>(ElementReference element, DotNetObjectReference<T> listener) where T : class => js.InvokeVoidAsync("portal.watchWidth", element, listener);
    public ValueTask StopWatchingAsync(ElementReference element) => js.InvokeVoidAsync("portal.stopWatching", element);
    public ValueTask<bool> ConfirmAsync(string question) => js.InvokeAsync<bool>("confirm", question);

    /// <summary>Gives a file that only exists in memory an address, to show it in a frame or a new tab.</summary>
    public ValueTask<string> CreateFileUrlAsync(byte[] content, string type) => js.InvokeAsync<string>("portal.createFileUrl", content, type);
    public ValueTask ReleaseFileUrlAsync(string url) => js.InvokeVoidAsync("URL.revokeObjectURL", url);

    public ValueTask DownloadAsync(string url, string fileName) => js.InvokeVoidAsync("portal.download", url, fileName);

    /// <summary>Opens the default mail program with a new message. A web page can't add the attachment itself.</summary>
    public ValueTask OpenMailAsync(IEnumerable<string> recipients, string subject, string body) => js.InvokeVoidAsync("portal.openMail", recipients, subject, body);

    public ValueTask<bool> CopyAsync(string text) => js.InvokeAsync<bool>("portal.copy", text);

    // Unsaved work, kept until the tab is closed. That way it survives a reload.
    public ValueTask WriteDraftAsync<T>(string key, T draft) => js.InvokeVoidAsync("sessionStorage.setItem", key, JsonSerializer.Serialize(draft));
    public async Task<T?> ReadDraftAsync<T>(string key) => await js.InvokeAsync<string?>("sessionStorage.getItem", key) is { } json ? JsonSerializer.Deserialize<T>(json) : default;
    public ValueTask RemoveDraftAsync(string key) => js.InvokeVoidAsync("sessionStorage.removeItem", key);

    /// <summary>True on most phones: there a file can be passed on to the mail app directly.</summary>
    public ValueTask<bool> CanShareFilesAsync() => js.InvokeAsync<bool>("portal.canShareFiles");
    public ValueTask ShareFileAsync(string url, string fileName, string title) => js.InvokeVoidAsync("portal.shareFile", url, fileName, title);
}
