using System.Threading.Channels;
using InnSide.Contracts;
using InnSide.Contracts.Messaging;
using InnSide.Contracts.Realtime;
using InnSide.Contracts.Requests;
using InnSide.Contracts.Rooms;
using InnSide.Contracts.ShiftLog;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace InnSide.Tests.Infrastructure;

public static class HubConnections
{
    /// <summary>
    /// A hub connection that isn't started yet, signed in with <paramref name="cookie"/> (or anonymous).
    /// TestServer has no real sockets, so it connects with long polling through the server's handler.
    /// </summary>
    public static HubConnection CreateHubConnection(this InnSideAppFactory factory, string? cookie) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, ApiRoutes.Hub.TrimStart('/')), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                if (cookie is not null)
                {
                    options.Headers["Cookie"] = cookie;
                }
            })
            .Build();

    /// <summary>Signs in as <paramref name="userName"/>, connects, and records every request event it receives.</summary>
    public static Task<HubEventListener<RequestChangedEvent>> ListenForRequestEventsAsync(this InnSideAppFactory factory, string userName) =>
        factory.ListenForAsync<RequestChangedEvent>(userName, nameof(IInnSideClient.RequestChanged));

    /// <summary>Signs in as <paramref name="userName"/>, connects, and records every overdue request it's told about.</summary>
    public static Task<HubEventListener<RequestSummaryDto>> ListenForOverdueRequestsAsync(this InnSideAppFactory factory, string userName) =>
        factory.ListenForAsync<RequestSummaryDto>(userName, nameof(IInnSideClient.RequestOverdue));

    /// <summary>Signs in as <paramref name="userName"/>, connects, and records every room update it receives.</summary>
    public static Task<HubEventListener<RoomUpdatedEvent>> ListenForRoomEventsAsync(this InnSideAppFactory factory, string userName) =>
        factory.ListenForAsync<RoomUpdatedEvent>(userName, nameof(IInnSideClient.RoomUpdated));

    /// <summary>Signs in as <paramref name="userName"/>, connects, and records every shift note event it receives.</summary>
    public static Task<HubEventListener<ShiftNoteChangedEvent>> ListenForShiftNoteEventsAsync(this InnSideAppFactory factory, string userName) =>
        factory.ListenForAsync<ShiftNoteChangedEvent>(userName, nameof(IInnSideClient.ShiftNoteChanged));

    /// <summary>Signs in as <paramref name="userName"/>, connects, and records every new message it receives.</summary>
    public static Task<HubEventListener<MessageCreatedEvent>> ListenForMessageEventsAsync(this InnSideAppFactory factory, string userName) =>
        factory.ListenForAsync<MessageCreatedEvent>(userName, nameof(IInnSideClient.MessageCreated));

    /// <summary>Signs in as <paramref name="userName"/>, connects, and records every deleted message it's told about.</summary>
    public static Task<HubEventListener<MessageDeletedEvent>> ListenForDeletedMessagesAsync(this InnSideAppFactory factory, string userName) =>
        factory.ListenForAsync<MessageDeletedEvent>(userName, nameof(IInnSideClient.MessageDeleted));

    /// <summary>Signs in as <paramref name="userName"/>, connects, and records every time it's told someone is typing.</summary>
    public static Task<HubEventListener<UserTypingEvent>> ListenForTypingEventsAsync(this InnSideAppFactory factory, string userName) =>
        factory.ListenForAsync<UserTypingEvent>(userName, nameof(IInnSideClient.UserTyping));

    private static async Task<HubEventListener<TEvent>> ListenForAsync<TEvent>(
        this InnSideAppFactory factory, string userName, string methodName)
    {
        var connection = factory.CreateHubConnection(await factory.GetSignInCookieAsync(userName));
        var listener = new HubEventListener<TEvent>(connection, methodName);
        await connection.StartAsync(TestContext.Current.CancellationToken);
        return listener;
    }
}

/// <summary>A signed-in hub connection that keeps every event of one kind, e.g. every <see cref="IInnSideClient.RequestChanged"/>.</summary>
public sealed class HubEventListener<TEvent> : IAsyncDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly HubConnection _connection;
    private readonly Channel<TEvent> _events = Channel.CreateUnbounded<TEvent>();

    public HubEventListener(HubConnection connection, string methodName)
    {
        _connection = connection;
        _connection.On<TEvent>(methodName, received =>
        {
            _events.Writer.TryWrite(received);
            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// Waits for an event matching <paramref name="match"/>, skipping others (tests run in parallel and
    /// share the demo hotel, so other tests' events arrive too).
    /// </summary>
    public async Task<TEvent> WaitForAsync(Func<TEvent, bool> match)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(Timeout);

        await foreach (var received in _events.Reader.ReadAllAsync(timeout.Token))
        {
            if (match(received))
            {
                return received;
            }
        }

        throw new InvalidOperationException("The event stream ended.");
    }

    /// <summary>Whether any event received so far matches. Doesn't wait, and uses up what it reads.</summary>
    public bool HasReceived(Func<TEvent, bool> match)
    {
        var found = false;
        while (_events.Reader.TryRead(out var received))
        {
            found |= match(received);
        }

        return found;
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}
