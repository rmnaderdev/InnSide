using InnSide.Contracts.Realtime;
using InnSide.Contracts.ShiftLog;
using Microsoft.Extensions.Logging;

namespace InnSide.UI.Services;

/// <summary>
/// Listens for shift note events for the whole session and keeps the must-read notes the user
/// still has to acknowledge (docs/DESIGN.md "Shift log"). The Shift log badge, Home's must-read
/// banner and the Shift log's pinned cards all read <see cref="Pending"/>. Pages subscribe to
/// <see cref="Changed"/> to update their own lists live.
/// </summary>
public sealed class ShiftLogAlerts(
    InnSideApiClient api,
    RealtimeClient realtime,
    AuthSession auth,
    NavBadges badges,
    ILogger<ShiftLogAlerts> logger) : IDisposable
{
    // Realtime handlers run off the UI thread in the MAUI app.
    private readonly Lock _lock = new();
    private List<ShiftNoteDto> _pending = [];
    private IDisposable? _subscription;
    private IDisposable? _reconnected;

    /// <summary>
    /// Every shift note event, after <see cref="Pending"/> is updated. Raised off the UI thread in the MAUI app.
    /// </summary>
    public event Action<ShiftNoteChangedEvent>? Changed;

    /// <summary>Raised when <see cref="Pending"/> changes. Raised off the UI thread in the MAUI app.</summary>
    public event Action? PendingChanged;

    /// <summary>Whether <see cref="Pending"/> has been loaded at least once, so an empty list means "nothing to acknowledge".</summary>
    public bool IsLoaded { get; private set; }

    /// <summary>Must-read notes the user still has to acknowledge, newest first. Empty until the first load.</summary>
    public IReadOnlyList<ShiftNoteDto> Pending
    {
        get
        {
            lock (_lock)
            {
                return [.. _pending];
            }
        }
    }

    /// <summary>
    /// Starts listening and loads the pending notes. Safe to call repeatedly; the app shell calls it
    /// once the user is signed in, before the realtime connection starts.
    /// </summary>
    public void EnsureStarted()
    {
        lock (_lock)
        {
            if (_subscription is not null)
            {
                return;
            }

            _subscription = realtime.On<ShiftNoteChangedEvent>(nameof(IInnSideClient.ShiftNoteChanged), OnChangedAsync);

            // Events sent while offline are lost, so catch up once the connection is back.
            _reconnected = realtime.OnReconnected(ReloadAsync);
        }

        _ = ReloadAsync();
    }

    /// <summary>Loads the pending notes from the server. If that fails, the list stays as it was.</summary>
    public async Task ReloadAsync()
    {
        List<ShiftNoteDto> pending;
        try
        {
            pending = await api.GetMustReadNotesAsync();
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "Couldn't load the must-read notes.");
            return;
        }

        lock (_lock)
        {
            _pending = pending;
        }

        IsLoaded = true;
        Publish();
    }

    /// <summary>The user acknowledged a note on this device: drop it now rather than waiting for the event.</summary>
    public void Acknowledged(ShiftNoteDto note) => Apply(note);

    public void Dispose()
    {
        _subscription?.Dispose();
        _reconnected?.Dispose();
    }

    private Task OnChangedAsync(ShiftNoteChangedEvent change)
    {
        Apply(change.Note);
        Changed?.Invoke(change);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Adds, updates or drops the note, depending on whether the user still has to acknowledge it.
    /// Updates matter too: a pinned card shows who else has acknowledged it.
    /// </summary>
    private void Apply(ShiftNoteDto note)
    {
        if (auth.CurrentUser is not { } me)
        {
            return;
        }

        var isPending = note.IsPendingFor(me.Id, me.Department.Id);
        lock (_lock)
        {
            var index = _pending.FindIndex(n => n.Id == note.Id);
            if (index < 0 && !isPending)
            {
                return;
            }

            if (index >= 0)
            {
                _pending.RemoveAt(index);
            }

            if (isPending)
            {
                _pending.Add(note);
                _pending.Sort((a, b) => b.CreatedAt.CompareTo(a.CreatedAt));
            }
        }

        Publish();
    }

    private void Publish()
    {
        int count;
        lock (_lock)
        {
            count = _pending.Count;
        }

        badges.Set(NavSection.ShiftLog, count);
        PendingChanged?.Invoke();
    }
}
