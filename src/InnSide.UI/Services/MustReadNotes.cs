using InnSide.Contracts.Auth;
using InnSide.Contracts.Realtime;
using InnSide.Contracts.ShiftLog;
using Microsoft.Extensions.Logging;

namespace InnSide.UI.Services;

/// <summary>
/// The must-read notes the signed-in user still has to acknowledge, kept current for the whole
/// session. It drives the Shift log badge, Home's must-read banner and the room board's shift log
/// card, and passes every shift note event on to the Shift log page through <see cref="NoteChanged"/>.
/// </summary>
public sealed class MustReadNotes(
    InnSideApiClient api,
    RealtimeClient realtime,
    AuthSession auth,
    NavBadges badges,
    ILogger<MustReadNotes> logger) : IDisposable
{
    // Realtime handlers run off the UI thread in the MAUI app.
    private readonly Lock _lock = new();
    private List<ShiftNoteDto> _pending = [];
    private IDisposable? _subscription;
    private IDisposable? _reconnected;
    private bool _acknowledgedAny;

    /// <summary>The pending list changed, or finished loading. Raised off the UI thread in the MAUI app.</summary>
    public event Action? Changed;

    /// <summary>Every shift note event, after the pending list is updated. Raised off the UI thread in the MAUI app.</summary>
    public event Action<ShiftNoteChangedEvent>? NoteChanged;

    /// <summary>Whether the first load has finished.</summary>
    public bool IsLoaded { get; private set; }

    /// <summary>Unacknowledged must-read notes for the user, newest first.</summary>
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

    /// <summary>Whether the user has acknowledged a note during this session (for the room board's "you've read it" card).</summary>
    public bool AcknowledgedAny
    {
        get
        {
            lock (_lock)
            {
                return _acknowledgedAny;
            }
        }
    }

    /// <summary>Starts listening and loads the list. Safe to call repeatedly; the app shell calls it once the user is signed in.</summary>
    public void EnsureStarted()
    {
        lock (_lock)
        {
            if (_subscription is not null)
            {
                return;
            }

            _subscription = realtime.On<ShiftNoteChangedEvent>(nameof(IInnSideClient.ShiftNoteChanged), OnNoteChangedAsync);
            _reconnected = realtime.OnReconnected(RefreshAsync);
        }

        _ = RefreshAsync();
    }

    /// <summary>Reloads the list from the server. Failures leave the current list in place.</summary>
    public async Task RefreshAsync()
    {
        try
        {
            var pending = await api.GetMustReadNotesAsync();
            lock (_lock)
            {
                _pending = pending;
                IsLoaded = true;
            }

            Publish();
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "Couldn't load must-read notes.");
        }
    }

    /// <summary>The user acknowledged <paramref name="note"/> (the server's updated copy).</summary>
    public void Acknowledged(ShiftNoteDto note)
    {
        lock (_lock)
        {
            _pending.RemoveAll(n => n.Id == note.Id);
            _acknowledgedAny = true;
        }

        Publish();
    }

    public void Dispose()
    {
        _subscription?.Dispose();
        _reconnected?.Dispose();
    }

    private Task OnNoteChangedAsync(ShiftNoteChangedEvent change)
    {
        if (auth.CurrentUser is { } me)
        {
            Apply(change.Note, me);
        }

        NoteChanged?.Invoke(change);
        return Task.CompletedTask;
    }

    /// <summary>Adds, refreshes or removes the note, so acknowledgment counts on pinned cards stay current too.</summary>
    private void Apply(ShiftNoteDto note, CurrentUserDto me)
    {
        var changed = false;
        lock (_lock)
        {
            var index = _pending.FindIndex(n => n.Id == note.Id);
            var pending = note.NeedsAcknowledgmentFrom(me.Id, me.Department.Id);

            if (pending && index >= 0)
            {
                _pending[index] = note;
                changed = true;
            }
            else if (pending)
            {
                _pending.Add(note);
                _pending.Sort((a, b) => b.CreatedAt.CompareTo(a.CreatedAt));
                changed = true;
            }
            else if (index >= 0)
            {
                _pending.RemoveAt(index);
                _acknowledgedAny |= note.Acknowledgments.Any(a => a.User.Id == me.Id);
                changed = true;
            }
        }

        if (changed)
        {
            Publish();
        }
    }

    private void Publish()
    {
        badges.Set(NavSection.ShiftLog, Pending.Count);
        Changed?.Invoke();
    }
}
