using InnSide.Tests.Infrastructure;
using Microsoft.AspNetCore.SignalR.Client;

namespace InnSide.Tests;

public sealed class HubTests(InnSideAppFactory factory)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Hub_rejects_signed_out_connections()
    {
        await using var connection = factory.CreateHubConnection(cookie: null);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync(CancellationToken));

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, error.StatusCode);
    }

    [Fact]
    public async Task Hub_accepts_signed_in_users()
    {
        var cookie = await factory.GetSignInCookieAsync("maria");
        await using var connection = factory.CreateHubConnection(cookie);

        await connection.StartAsync(CancellationToken);

        Assert.Equal(HubConnectionState.Connected, connection.State);
    }
}
