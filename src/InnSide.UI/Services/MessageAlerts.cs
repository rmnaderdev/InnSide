using InnSide.Contracts.Messaging;
using InnSide.Contracts.Realtime;
using Microsoft.Extensions.Logging;

namespace InnSide.UI.Services;

/// <summary>
/// Keeps the signed-in user's conversations, with their latest message and unread count, live for
/// the whole session. The Messages badge (total unread) and the Messages list read
/// <see cref="Conversations"/>; pages subscribe to <see cref="Changed"/> to redraw. The open
/// conversation screen reports itself with <see cref="Opened"/>, so messages arriving there aren't
/// counted as unread, and listens to <see cref="MessageReceived"/> to show them.
/// </summary>
public sealed class MessageAlerts(
    InnSideApiClient api,
    RealtimeClient realtime,
    AuthSession auth,
    NavBadges badges,
    ILogger<MessageAlerts> logger) : IDisposable
{
    // Realtime handlers run off the UI thread in the MAUI app.
    private readonly Lock _lock = new();
    private List<ConversationSummaryDto> _conversations = [];
    private IDisposable? _subscription;
    private IDisposable? _deletedSubscription;
    private IDisposable? _reconnected;
    private Guid? _openConversationId;

    // Counts live changes to the list, so a reload that started before one doesn't overwrite it.
    private int _version;

    /// <summary>Every new message, after the list is updated. Raised off the UI thread in the MAUI app.</summary>
    public event Action<MessageDto>? MessageReceived;

    /// <summary>Raised when <see cref="Conversations"/> changes. Raised off the UI thread in the MAUI app.</summary>
    public event Action? Changed;

    /// <summary>Whether <see cref="Conversations"/> has been loaded at least once.</summary>
    public bool IsLoaded { get; private set; }

    /// <summary>The conversations in list order: channels, then direct messages, latest first. Empty until the first load.</summary>
    public IReadOnlyList<ConversationSummaryDto> Conversations
    {
        get
        {
            lock (_lock)
            {
                return [.. _conversations];
            }
        }
    }

    /// <summary>
    /// Starts listening and loads the conversations. Safe to call repeatedly; the app shell calls it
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

            _subscription = realtime.On<MessageCreatedEvent>(nameof(IInnSideClient.MessageCreated), OnMessageCreatedAsync);
            _deletedSubscription = realtime.On<MessageDeletedEvent>(nameof(IInnSideClient.MessageDeleted), OnMessageDeletedAsync);

            // Messages sent while offline are lost, so catch up once the connection is back.
            _reconnected = realtime.OnReconnected(ReloadAsync);
        }

        _ = ReloadAsync();
    }

    /// <summary>
    /// Loads the conversations from the server. If a live change lands while the request is out,
    /// the response is already stale, so it asks again. If loading fails, the list stays as it was.
    /// </summary>
    public async Task ReloadAsync()
    {
        const int MaxAttempts = 3;
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            int version;
            lock (_lock)
            {
                version = _version;
            }

            List<ConversationSummaryDto> conversations;
            try
            {
                conversations = await api.GetConversationsAsync();
            }
            catch (HttpRequestException ex)
            {
                logger.LogWarning(ex, "Couldn't load the conversations.");
                return;
            }

            lock (_lock)
            {
                // After the last attempt, take it anyway: the next event or reload corrects it.
                if (version != _version && attempt < MaxAttempts)
                {
                    continue;
                }

                _conversations = conversations;
                IsLoaded = true;
            }

            Publish();
            return;
        }
    }

    /// <summary>
    /// The conversation screen is showing this conversation: messages arriving in it are read as
    /// they come, so they don't add to its unread count.
    /// </summary>
    public void Opened(Guid conversationId)
    {
        lock (_lock)
        {
            _openConversationId = conversationId;
        }
    }

    /// <summary>The conversation screen closed, or moved to another conversation.</summary>
    public void Closed(Guid conversationId)
    {
        lock (_lock)
        {
            if (_openConversationId == conversationId)
            {
                _openConversationId = null;
            }
        }
    }

    /// <summary>The server marked a conversation read: take its new state, with no unread messages.</summary>
    public void MarkedRead(ConversationSummaryDto conversation)
    {
        lock (_lock)
        {
            var index = _conversations.FindIndex(c => c.Id == conversation.Id);
            if (index < 0)
            {
                return;
            }

            _conversations[index] = conversation;
            _version++;
        }

        Publish();
    }

    public void Dispose()
    {
        _subscription?.Dispose();
        _deletedSubscription?.Dispose();
        _reconnected?.Dispose();
    }

    /// <summary>
    /// Moves the message into its conversation's preview and counts it as unread, unless the user sent
    /// it or has that conversation open. Sending marks a conversation read on the server, so the user's
    /// own message clears the count.
    /// A message in a conversation the list doesn't have yet (someone's first direct message to the
    /// user) reloads the list.
    /// </summary>
    private Task OnMessageCreatedAsync(MessageCreatedEvent created)
    {
        var message = created.Message;
        var fromMe = message.Sender.Id == auth.CurrentUser?.Id;
        bool known;

        lock (_lock)
        {
            var index = _conversations.FindIndex(c => c.Id == message.ConversationId);
            known = index >= 0;
            if (known)
            {
                var conversation = _conversations[index];
                var isOpen = message.ConversationId == _openConversationId;
                _conversations[index] = conversation with
                {
                    LastMessage = message,
                    UnreadCount = fromMe ? 0 : isOpen ? conversation.UnreadCount : conversation.UnreadCount + 1,
                };
                _conversations = InListOrder(_conversations);
            }

            _version++;
        }

        MessageReceived?.Invoke(message);

        if (!known)
        {
            return ReloadAsync();
        }

        Publish();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Reloads the list: only the server knows whether the deleted message was unread, or the latest one.
    /// </summary>
    private Task OnMessageDeletedAsync(MessageDeletedEvent deleted)
    {
        lock (_lock)
        {
            _version++;
        }

        return ReloadAsync();
    }

    /// <summary>The server's order: channels as they are, then direct messages with the latest first.</summary>
    private static List<ConversationSummaryDto> InListOrder(List<ConversationSummaryDto> conversations) =>
    [
        .. conversations.Where(c => c.Kind != ConversationKind.Direct),
        .. conversations
            .Where(c => c.Kind == ConversationKind.Direct)
            .OrderByDescending(c => c.LastMessage?.CreatedAt),
    ];

    private void Publish()
    {
        int unread;
        lock (_lock)
        {
            unread = _conversations.Sum(c => c.UnreadCount);
        }

        badges.Set(NavSection.Messages, unread);
        Changed?.Invoke();
    }
}
