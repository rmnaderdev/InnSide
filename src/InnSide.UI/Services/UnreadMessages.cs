using InnSide.Contracts.Messaging;
using InnSide.Contracts.Realtime;
using Microsoft.Extensions.Logging;

namespace InnSide.UI.Services;

/// <summary>
/// The user's conversations with their last message and unread count, kept current for the whole
/// session. It drives the Messages badge, the Messages list and Home's unread section, and passes
/// each new message on to the open conversation through <see cref="MessageReceived"/>.
/// </summary>
/// <remarks>
/// While a conversation is open (<see cref="Opened"/>), messages arriving in it count as read
/// straight away, and the server is told so other devices clear their badges too.
/// </remarks>
public sealed class UnreadMessages(
    InnSideApiClient api,
    RealtimeClient realtime,
    AuthSession auth,
    NavBadges badges,
    ILogger<UnreadMessages> logger) : IDisposable
{
    // Realtime handlers run off the UI thread in the MAUI app.
    private readonly Lock _lock = new();
    private List<ConversationDto> _conversations = [];
    private readonly List<IDisposable> _subscriptions = [];
    private Guid? _open;

    /// <summary>The list or a count changed, or the first load finished. Raised off the UI thread in the MAUI app.</summary>
    public event Action? Changed;

    /// <summary>Every new message, after counts are updated. Raised off the UI thread in the MAUI app.</summary>
    public event Action<MessageCreatedEvent>? MessageReceived;

    public bool IsLoaded { get; private set; }

    /// <summary>Channels (all staff, then departments), then direct messages, most recent first.</summary>
    public IReadOnlyList<ConversationDto> Conversations
    {
        get
        {
            lock (_lock)
            {
                return [.. _conversations];
            }
        }
    }

    public int TotalUnread
    {
        get
        {
            lock (_lock)
            {
                return _conversations.Sum(c => c.UnreadCount);
            }
        }
    }

    /// <summary>Starts listening and loads the list. Safe to call repeatedly; the app shell calls it once the user is signed in.</summary>
    public void EnsureStarted()
    {
        lock (_lock)
        {
            if (_subscriptions.Count > 0)
            {
                return;
            }

            _subscriptions.Add(realtime.On<MessageCreatedEvent>(nameof(IInnSideClient.MessageCreated), OnMessageCreatedAsync));
            _subscriptions.Add(realtime.On<ConversationReadEvent>(nameof(IInnSideClient.ConversationRead), OnConversationReadAsync));
            _subscriptions.Add(realtime.OnReconnected(RefreshAsync));
        }

        _ = RefreshAsync();
    }

    /// <summary>Reloads the list from the server. Failures leave the current list in place.</summary>
    public async Task RefreshAsync()
    {
        try
        {
            var conversations = await api.GetConversationsAsync();
            Guid? open;
            lock (_lock)
            {
                _conversations = conversations;
                IsLoaded = true;
                open = _open;
            }

            // A message may have arrived in the open conversation while it was offline.
            if (open is { } id && conversations.Any(c => c.Id == id && c.UnreadCount > 0))
            {
                await MarkReadAsync(id);
                return;
            }

            Publish();
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "Couldn't load conversations.");
        }
    }

    /// <summary>The user is looking at <paramref name="conversationId"/>: it's read now, and stays read while it's open.</summary>
    public async Task Opened(Guid conversationId)
    {
        lock (_lock)
        {
            _open = conversationId;
        }

        await MarkReadAsync(conversationId);
    }

    public void Closed(Guid conversationId)
    {
        lock (_lock)
        {
            if (_open == conversationId)
            {
                _open = null;
            }
        }
    }

    /// <summary>Clears the conversation's count here, then on the server (which tells the user's other devices).</summary>
    public async Task MarkReadAsync(Guid conversationId)
    {
        Update(conversationId, c => c with { UnreadCount = 0 });

        try
        {
            var read = await api.MarkConversationReadAsync(conversationId);
            Update(conversationId, c => c with { LastReadAt = read.LastReadAt });
        }
        catch (Exception ex) when (ex is HttpRequestException or ApiProblemException)
        {
            logger.LogWarning(ex, "Couldn't mark conversation {ConversationId} read.", conversationId);
        }
    }

    public void Dispose()
    {
        foreach (var subscription in _subscriptions)
        {
            subscription.Dispose();
        }
    }

    private async Task OnMessageCreatedAsync(MessageCreatedEvent created)
    {
        var message = created.Message;
        var fromMe = message.Sender.Id == auth.CurrentUser?.Id;
        bool known;
        bool isOpen;

        lock (_lock)
        {
            var index = _conversations.FindIndex(c => c.Id == created.ConversationId);
            known = index >= 0;
            isOpen = _open == created.ConversationId;

            if (known)
            {
                var conversation = _conversations[index];
                _conversations[index] = conversation with
                {
                    LastMessage = message,
                    UnreadCount = fromMe || isOpen ? 0 : conversation.UnreadCount + 1,
                };
                Sort();
            }
        }

        MessageReceived?.Invoke(created);

        if (!known)
        {
            // Someone started a direct message with the user: load it with its name and count.
            await RefreshAsync();
        }
        else if (isOpen && !fromMe)
        {
            await MarkReadAsync(created.ConversationId);
        }
        else
        {
            Publish();
        }
    }

    private Task OnConversationReadAsync(ConversationReadEvent read)
    {
        // Read on another device: anything newer than what it read still counts.
        Update(read.ConversationId, c => c with
        {
            LastReadAt = read.LastReadAt,
            UnreadCount = c.LastMessage is { } last && last.CreatedAt > read.LastReadAt ? c.UnreadCount : 0,
        });
        return Task.CompletedTask;
    }

    private void Update(Guid conversationId, Func<ConversationDto, ConversationDto> change)
    {
        lock (_lock)
        {
            var index = _conversations.FindIndex(c => c.Id == conversationId);
            if (index < 0)
            {
                return;
            }

            _conversations[index] = change(_conversations[index]);
        }

        Publish();
    }

    /// <summary>Channels keep the server's order; direct messages go most recent first. Call inside the lock.</summary>
    private void Sort() =>
        _conversations = _conversations
            .OrderBy(c => c.Kind == ConversationKind.Direct)
            .ThenByDescending(c => c.Kind == ConversationKind.Direct ? c.LastMessage?.CreatedAt ?? DateTimeOffset.MinValue : DateTimeOffset.MinValue)
            .ToList();

    private void Publish()
    {
        badges.Set(NavSection.Messages, TotalUnread);
        Changed?.Invoke();
    }
}
