using InnSide.Contracts;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Logging;

namespace InnSide.UI.Services;

/// <summary>
/// The connection to the server's SignalR hub. It keeps reconnecting for as long as the user
/// is signed in. Events can be missed while it's offline, so pages register
/// <see cref="OnReconnected"/> to reload their data once it's back.
/// </summary>
/// <remarks>
/// Handlers can run off the UI thread (in the MAUI app), so components should wrap
/// UI updates in <c>InvokeAsync</c>.
/// </remarks>
public sealed class RealtimeClient : IAsyncDisposable
{
    private static readonly TimeSpan[] RetryDelays =
        [TimeSpan.Zero, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5)];

    private readonly HubConnection _connection;
    private readonly ILogger<RealtimeClient> _logger;
    private readonly List<Func<Task>> _reconnectedHandlers = [];
    private CancellationTokenSource? _running;
    private bool _hasConnected;

    public RealtimeClient(HttpClient http, ApiCredentials credentials, ILogger<RealtimeClient> logger)
    {
        _logger = logger;
        var baseAddress = http.BaseAddress ?? throw new InvalidOperationException("The API HttpClient has no BaseAddress.");

        _connection = new HubConnectionBuilder()
            .WithUrl(new Uri(baseAddress, ApiRoutes.Hub.TrimStart('/')), options =>
            {
                // The browser's connection carries the sign-in cookie; the MAUI app sends its token.
                if (credentials.UsesTokens)
                {
                    options.AccessTokenProvider = async () => await credentials.GetAccessTokenAsync();
                }
            })
            .WithAutomaticReconnect(new RetryForeverPolicy())
            .Build();

        _connection.Reconnecting += _ =>
        {
            StateChanged?.Invoke();
            return Task.CompletedTask;
        };
        _connection.Reconnected += _ =>
        {
            StateChanged?.Invoke();
            return RaiseReconnectedAsync();
        };
        _connection.Closed += OnClosed;
    }

    /// <summary>Raised when the connection connects, drops or comes back.</summary>
    public event Action? StateChanged;

    public HubConnectionState State => _connection.State;

    /// <summary>Starts connecting in the background, retrying until it succeeds. Safe to call repeatedly.</summary>
    public void EnsureStarted()
    {
        if (_running is not null)
        {
            return;
        }

        _running = new CancellationTokenSource();
        _ = ConnectAsync(_running.Token);
    }

    /// <summary>Disconnects and stops retrying. Call it when the user signs out.</summary>
    public async Task StopAsync()
    {
        if (_running is null)
        {
            return;
        }

        // Clear _running first so the Closed event below doesn't start reconnecting.
        var running = _running;
        _running = null;
        _hasConnected = false;
        await running.CancelAsync();
        running.Dispose();

        await _connection.StopAsync();
    }

    /// <summary>Runs <paramref name="handler"/> when the server sends <paramref name="methodName"/>. Dispose the result to stop.</summary>
    public IDisposable On<T>(string methodName, Func<T, Task> handler) => _connection.On(methodName, handler);

    /// <summary>Runs <paramref name="handler"/> when the server sends <paramref name="methodName"/>, which has no arguments. Dispose the result to stop.</summary>
    public IDisposable On(string methodName, Func<Task> handler) => _connection.On(methodName, handler);

    /// <summary>Runs <paramref name="handler"/> after the connection comes back from a drop. Dispose the result to stop.</summary>
    public IDisposable OnReconnected(Func<Task> handler)
    {
        _reconnectedHandlers.Add(handler);
        return new Subscription(() => _reconnectedHandlers.Remove(handler));
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        await _connection.DisposeAsync();
    }

    private async Task ConnectAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; !cancellationToken.IsCancellationRequested; attempt++)
        {
            try
            {
                await _connection.StartAsync(cancellationToken);
                StateChanged?.Invoke();

                // A fresh start after the connection closed: anything sent meanwhile was missed.
                if (_hasConnected)
                {
                    await RaiseReconnectedAsync();
                }

                _hasConnected = true;
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Couldn't connect to the realtime hub. Retrying.");
            }

            try
            {
                await Task.Delay(RetryDelay(attempt), cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    // Automatic reconnect retries forever, so this runs after StopAsync, or when the server
    // closes the connection for good. In the second case, start over.
    private Task OnClosed(Exception? error)
    {
        StateChanged?.Invoke();

        if (_running is { } running)
        {
            _logger.LogWarning(error, "The realtime connection closed. Reconnecting.");
            _ = ConnectAsync(running.Token);
        }

        return Task.CompletedTask;
    }

    private async Task RaiseReconnectedAsync()
    {
        foreach (var handler in _reconnectedHandlers.ToList())
        {
            try
            {
                await handler();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "A reconnect handler failed.");
            }
        }
    }

    private static TimeSpan RetryDelay(int attempt) => RetryDelays[Math.Min(attempt, RetryDelays.Length - 1)];

    private sealed class RetryForeverPolicy : IRetryPolicy
    {
        public TimeSpan? NextRetryDelay(RetryContext retryContext) => RetryDelay((int)retryContext.PreviousRetryCount);
    }

    private sealed class Subscription(Action unsubscribe) : IDisposable
    {
        public void Dispose() => unsubscribe();
    }
}
