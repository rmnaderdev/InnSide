using InnSide.Contracts.Auth;
using InnSide.Tests.Infrastructure;
using InnSide.UI.Services;
using InnSide.Web.Data.Seed;

namespace InnSide.Tests;

/// <summary>
/// The shared API client the way the MAUI app runs it: signing in for a bearer token, keeping it in
/// token storage, sending it with every request, and forgetting it on sign-out.
/// </summary>
public sealed class AppTokenClientTests(InnSideAppFactory factory)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Signing_in_keeps_a_token_that_every_request_then_carries()
    {
        var storage = new MemoryTokenStorage();
        var api = CreateAppClient(storage);

        Assert.True(await api.LoginAsync(new LoginRequest { UserName = "maria", Password = DemoData.Password }, CancellationToken));

        Assert.NotNull(storage.Token);
        var me = await api.GetCurrentUserAsync(CancellationToken);
        Assert.Equal("maria", me?.UserName);
        Assert.Contains(await api.GetConversationsAsync(CancellationToken), c => c.Name == "Housekeeping");
    }

    [Fact]
    public async Task A_new_launch_signs_in_with_the_stored_token()
    {
        var storage = new MemoryTokenStorage();
        Assert.True(await CreateAppClient(storage).DemoLoginAsync("alex", CancellationToken));

        // A fresh client, as after the app restarts, reads the token from storage.
        var me = await CreateAppClient(storage).GetCurrentUserAsync(CancellationToken);

        Assert.Equal("alex", me?.UserName);
    }

    [Fact]
    public async Task Signing_out_or_an_expired_token_forgets_it()
    {
        var storage = new MemoryTokenStorage();
        var api = CreateAppClient(storage);
        Assert.True(await api.DemoLoginAsync("dave", CancellationToken));

        await api.LogoutAsync(CancellationToken);
        Assert.Null(storage.Token);
        Assert.Null(await api.GetCurrentUserAsync(CancellationToken));

        // A token the server no longer accepts is dropped, so the app shows the sign-in page.
        await storage.SetAsync("expired-or-forged");
        Assert.Null(await CreateAppClient(storage).GetCurrentUserAsync(CancellationToken));
        Assert.Null(storage.Token);
    }

    [Fact]
    public async Task A_wrong_password_keeps_no_token()
    {
        var storage = new MemoryTokenStorage();

        Assert.False(await CreateAppClient(storage).LoginAsync(new LoginRequest { UserName = "maria", Password = "wrong" }, CancellationToken));
        Assert.Null(storage.Token);
    }

    /// <summary>The client as the MAUI host sets it up, with the test server in place of the network.</summary>
    private InnSideApiClient CreateAppClient(ITokenStorage storage)
    {
        var credentials = new ApiCredentials(storage);
        var http = new HttpClient(new BearerTokenHandler(credentials) { InnerHandler = factory.Server.CreateHandler() })
        {
            BaseAddress = factory.Server.BaseAddress,
        };
        return new InnSideApiClient(http, credentials);
    }

    /// <summary>Stands in for the MAUI app's SecureStorage.</summary>
    private sealed class MemoryTokenStorage : ITokenStorage
    {
        public string? Token { get; private set; }

        public Task<string?> GetAsync() => Task.FromResult(Token);

        public Task SetAsync(string token)
        {
            Token = token;
            return Task.CompletedTask;
        }

        public void Clear() => Token = null;
    }
}
