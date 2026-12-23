namespace InnSide.UI.Services;

/// <summary>
/// Carries a tapped notification from the MAUI host to the app shell. The tap may be what starts the
/// app, so the page to open waits here until someone is signed in and the shell takes it.
/// </summary>
public sealed class NotificationTaps
{
    private string? _path;

    /// <summary>Raised when a notification is tapped. Can be raised off the UI thread.</summary>
    public event Action? Tapped;

    /// <summary>Opens a page, e.g. "/requests/1047". Ignores anything that isn't a path inside the app: other apps can send these too.</summary>
    public void Open(string? path)
    {
        if (path is ['/', not ('/' or '\\'), ..])
        {
            _path = path;
            Tapped?.Invoke();
        }
    }

    /// <summary>The page waiting to be opened, relative to the app's base, or null. Each one is returned once.</summary>
    public string? Take() => Interlocked.Exchange(ref _path, null)?.TrimStart('/');
}
