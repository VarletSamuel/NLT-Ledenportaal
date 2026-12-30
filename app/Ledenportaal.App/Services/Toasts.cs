namespace Ledenportaal.App.Services;

public sealed record Toast(string Text, bool IsError);

/// <summary>Short messages at the bottom of the screen.</summary>
public sealed class Toasts
{
    private readonly List<Toast> items = [];

    public event Action? Changed;
    public IReadOnlyList<Toast> Items => items;

    public void Done(string text) => _ = ShowAsync(new(text, IsError: false), TimeSpan.FromSeconds(5));
    public void Error(string text) => _ = ShowAsync(new(text, IsError: true), TimeSpan.FromSeconds(12));

    public void Remove(Toast toast)
    {
        if (items.Remove(toast)) Changed?.Invoke();
    }

    private async Task ShowAsync(Toast toast, TimeSpan time)
    {
        items.Remove(toast);  // the same message twice is shown once
        items.Add(toast);
        Changed?.Invoke();
        await Task.Delay(time);
        Remove(toast);
    }
}
