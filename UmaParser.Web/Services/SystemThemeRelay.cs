using Microsoft.JSInterop;

namespace UmaParser.Web;

/// <summary>Receives the browser's color-scheme change while the saved mode is System.</summary>
internal sealed class SystemThemeRelay
{
    public event Action<string>? Changed;

    [JSInvokable]
    public void OnSystemThemeChanged(string resolved) => Changed?.Invoke(resolved);
}
