namespace InnSide.UI.Services;

public enum ToastKind
{
    /// <summary>A new urgent request: red bell.</summary>
    Urgent,

    /// <summary>A new request, or one of yours was claimed.</summary>
    Request,

    /// <summary>One of your requests is done.</summary>
    Success,
}

/// <param name="ActionHref">Where the View action goes, relative to the app's base.</param>
public sealed record Toast(ToastKind Kind, string Title, string Body, string? ActionHref, string ActionText = "View")
{
    /// <summary>What the toast is about (a request's id), so opening it can dismiss the toast.</summary>
    public Guid? SubjectId { get; init; }
}

/// <summary>
/// The live toast (docs/DESIGN.md "App shell"): one dark card above the bottom navigation with a
/// View action and a dismiss button. A new toast replaces the current one; each hides on its own
/// after a while. <c>ToastHost</c> in the app shell shows it.
/// </summary>
public sealed class ToastService(TimeProvider time) : IDisposable
{
    private static readonly TimeSpan VisibleFor = TimeSpan.FromSeconds(12);

    private ITimer? _hideTimer;

    public Toast? Current { get; private set; }

    /// <summary>Raised when a toast appears or goes away. Can be raised off the UI thread.</summary>
    public event Action? Changed;

    public void Show(Toast toast)
    {
        _hideTimer?.Dispose();
        Current = toast;
        _hideTimer = time.CreateTimer(state => Hide((Toast)state!), toast, VisibleFor, Timeout.InfiniteTimeSpan);
        Changed?.Invoke();
    }

    public void Dismiss()
    {
        if (Current is { } toast)
        {
            Hide(toast);
        }
    }

    /// <summary>Hides the toast if it's about <paramref name="subjectId"/>: the user is already looking at it.</summary>
    public void DismissAbout(Guid subjectId)
    {
        if (Current is { } toast && toast.SubjectId == subjectId)
        {
            Hide(toast);
        }
    }

    public void Dispose() => _hideTimer?.Dispose();

    // Only hides the toast it was started for, not one that replaced it since.
    private void Hide(Toast toast)
    {
        if (!ReferenceEquals(Current, toast))
        {
            return;
        }

        Current = null;
        Changed?.Invoke();
    }
}
