using InnSide.Contracts;
using InnSide.Tests.Infrastructure;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace InnSide.Tests;

public sealed class HubTests(InnSideAppFactory factory)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Hub_rejects_signed_out_connections()
    {
        await using var connection = CreateConnection(cookie: null);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync(CancellationToken));

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, error.StatusCode);
    }

    [Fact]
    public async Task Hub_accepts_signed_in_users()
    {
        var cookie = await factory.GetSignInCookieAsync("maria");
        await using var connection = CreateConnection(cookie);

        await connection.StartAsync(CancellationToken);

        Assert.Equal(HubConnectionState.Connected, connection.State);
    }

    // TestServer has no real sockets, so connect with long polling through its handler.
    private HubConnection CreateConnection(string? cookie) =>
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
}
