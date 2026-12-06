using System.Threading.Channels;
using InnSide.Contracts;
using InnSide.Contracts.Realtime;
using InnSide.Contracts.Requests;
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
    public static async Task<RequestEventListener> ListenForRequestEventsAsync(this InnSideAppFactory factory, string userName)
    {
        var connection = factory.CreateHubConnection(await factory.GetSignInCookieAsync(userName));
        var listener = new RequestEventListener(connection);
        await connection.StartAsync(TestContext.Current.CancellationToken);
        return listener;
    }
}

/// <summary>A signed-in hub connection that keeps every <see cref="IInnSideClient.RequestChanged"/> event.</summary>
public sealed class RequestEventListener : IAsyncDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly HubConnection _connection;
    private readonly Channel<RequestChangedEvent> _events = Channel.CreateUnbounded<RequestChangedEvent>();

    public RequestEventListener(HubConnection connection)
    {
        _connection = connection;
        _connection.On<RequestChangedEvent>(nameof(IInnSideClient.RequestChanged), change =>
        {
            _events.Writer.TryWrite(change);
            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// Waits for an event matching <paramref name="match"/>, skipping others (tests run in parallel and
    /// share the demo hotel, so other tests' events arrive too).
    /// </summary>
    public async Task<RequestChangedEvent> WaitForAsync(Func<RequestChangedEvent, bool> match)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(Timeout);

        await foreach (var change in _events.Reader.ReadAllAsync(timeout.Token))
        {
            if (match(change))
            {
                return change;
            }
        }

        throw new InvalidOperationException("The event stream ended.");
    }

    /// <summary>Whether any event received so far matches. Doesn't wait, and uses up what it reads.</summary>
    public bool HasReceived(Func<RequestChangedEvent, bool> match)
    {
        var found = false;
        while (_events.Reader.TryRead(out var change))
        {
            found |= match(change);
        }

        return found;
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}
