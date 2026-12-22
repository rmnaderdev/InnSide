using InnSide.Contracts.Auth;
using InnSide.Contracts.Realtime;
using InnSide.Contracts.Requests;

namespace InnSide.UI.Services;

/// <summary>
/// Listens for request events for the whole session and turns them into what the user notices:
/// <list type="bullet">
/// <item>a toast when a request arrives for their department, or when someone claims or finishes one of theirs;</item>
/// <item>a toast when an urgent request has waited too long, for the people who should step in;</item>
/// <item>the Requests badge: arrivals for their department since they last opened Requests;</item>
/// <item>the "NEW" marker on queue rows, until they open the request or someone claims it.</item>
/// </list>
/// Pages subscribe to <see cref="Changed"/> to update their lists live. All of this is client
/// state, so it starts empty on every load (docs/DESIGN.md allows that for the badge).
/// </summary>
public sealed class RequestAlerts(RealtimeClient realtime, AuthSession auth, NavBadges badges, ToastService toasts) : IDisposable
{
    // Realtime handlers run off the UI thread in the MAUI app.
    private readonly Lock _lock = new();
    private readonly HashSet<Guid> _unseen = [];
    private IDisposable? _subscription;
    private IDisposable? _overdueSubscription;
    private bool _queueOpen;
    private int _arrivedSinceQueueOpened;

    /// <summary>Every request event, after alerts are raised. Raised off the UI thread in the MAUI app.</summary>
    public event Action<RequestChangedEvent>? Changed;

    /// <summary>Starts listening. Safe to call repeatedly; the app shell calls it once the user is signed in.</summary>
    public void EnsureStarted()
    {
        lock (_lock)
        {
            _subscription ??= realtime.On<RequestChangedEvent>(nameof(IInnSideClient.RequestChanged), OnRequestChangedAsync);
            _overdueSubscription ??= realtime.On<RequestSummaryDto>(nameof(IInnSideClient.RequestOverdue), OnRequestOverdueAsync);
        }
    }

    /// <summary>Whether to show the "NEW" marker: it arrived live, nobody has claimed it, and the user hasn't opened it.</summary>
    public bool IsNew(RequestSummaryDto request)
    {
        lock (_lock)
        {
            return request.Status == RequestStatus.Open && _unseen.Contains(request.Id);
        }
    }

    /// <summary>The user opened the request: drop its "NEW" marker and any toast about it.</summary>
    public void MarkSeen(Guid requestId)
    {
        lock (_lock)
        {
            _unseen.Remove(requestId);
        }

        toasts.DismissAbout(requestId);
    }

    /// <summary>The Requests page is showing: clear the badge, and don't count arrivals while it stays open.</summary>
    public void QueueOpened()
    {
        lock (_lock)
        {
            _queueOpen = true;
            _arrivedSinceQueueOpened = 0;
        }

        badges.Set(NavSection.Requests, 0);
    }

    public void QueueClosed()
    {
        lock (_lock)
        {
            _queueOpen = false;
        }
    }

    public void Dispose()
    {
        _subscription?.Dispose();
        _overdueSubscription?.Dispose();
    }

    private Task OnRequestChangedAsync(RequestChangedEvent change)
    {
        if (auth.CurrentUser is { } me && change.ActorId != me.Id)
        {
            Alert(change, me);
        }

        Changed?.Invoke(change);
        return Task.CompletedTask;
    }

    private Task OnRequestOverdueAsync(RequestSummaryDto request)
    {
        if (auth.CurrentUser is { } me && ShouldAlertOverdue(request, me))
        {
            toasts.Show(new Toast(
                ToastKind.Urgent,
                "Urgent request unclaimed",
                Join(request.Department.Name, request.Location?.Name, request.Title),
                RequestText.Href(request)) { SubjectId = request.Id });
        }

        return Task.CompletedTask;
    }

    /// <summary>Whether this user should hear that an urgent request is still unclaimed.</summary>
    private static bool ShouldAlertOverdue(RequestSummaryDto request, CurrentUserDto me)
    {
        // Want to show the alert if me is a manager,
        // or if me is in the department and nobody has claimed it yet,
        // or if me is the one who created it.
        return me.IsManager || request.Department.Id == me.Department.Id || request.CreatedBy.Id == me.Id;
    }

    private void Alert(RequestChangedEvent change, CurrentUserDto me)
    {
        var request = change.Request;

        if (change.Change == RequestChange.Created && request.Department.Id == me.Department.Id)
        {
            int? badge = null;
            lock (_lock)
            {
                _unseen.Add(request.Id);
                if (!_queueOpen)
                {
                    badge = ++_arrivedSinceQueueOpened;
                }
            }

            if (badge is { } count)
            {
                badges.Set(NavSection.Requests, count);
            }

            toasts.Show(new Toast(
                request.Priority == RequestPriority.Urgent ? ToastKind.Urgent : ToastKind.Request,
                request.Priority == RequestPriority.Urgent ? "New urgent request" : "New request",
                Join(request.Location?.Name, request.Title, request.CreatedBy.DisplayName),
                RequestText.Href(request)) { SubjectId = request.Id });
        }
        else if (request.CreatedBy.Id == me.Id && change.Change is RequestChange.Claimed or RequestChange.Completed)
        {
            var claimed = change.Change == RequestChange.Claimed;
            var who = claimed ? request.ClaimedBy?.DisplayName : request.CompletedBy?.DisplayName;

            toasts.Show(new Toast(
                claimed ? ToastKind.Request : ToastKind.Success,
                claimed ? $"{who} claimed your request" : $"{who} marked your request done",
                Join(request.DisplayNumber, request.Location?.Name, request.Title),
                RequestText.Href(request)) { SubjectId = request.Id });
        }
    }

    private static string Join(params string?[] parts) =>
        string.Join(" · ", parts.Where(part => !string.IsNullOrEmpty(part)));
}
