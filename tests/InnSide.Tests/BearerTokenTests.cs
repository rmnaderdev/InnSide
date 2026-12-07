using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading.Channels;
using InnSide.Contracts;
using InnSide.Contracts.Auth;
using InnSide.Contracts.Properties;
using InnSide.Contracts.Realtime;
using InnSide.Contracts.Requests;
using InnSide.Tests.Infrastructure;
using InnSide.Web.Data.Seed;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace InnSide.Tests;

/// <summary>
/// Bearer tokens for the MAUI app (Phase 6): the same login endpoints return a token instead of a
/// cookie, and the API and the hub accept it.
/// </summary>
public sealed class BearerTokenTests(InnSideAppFactory factory)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Signing_in_for_a_token_returns_one_and_sets_no_cookie()
    {
        using var client = factory.CreateCookieClient();

        using var response = await client.PostAsJsonAsync(
            $"{ApiRoutes.Auth.Login}?useTokens=true",
            new LoginRequest { UserName = "maria", Password = DemoData.Password },
            CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        var token = await response.Content.ReadFromJsonAsync<BearerTokenDto>(CancellationToken);
        Assert.NotNull(token);
        Assert.Equal("Bearer", token.TokenType);
        Assert.NotEmpty(token.AccessToken);
        Assert.Equal((long)TimeSpan.FromHours(12).TotalSeconds, token.ExpiresIn);
    }

    [Fact]
    public async Task A_token_reads_the_api_as_its_user_like_a_cookie_does()
    {
        using var maria = await CreateTokenClientAsync("maria");

        var me = await maria.GetFromJsonAsync<CurrentUserDto>(ApiRoutes.Auth.Me, CancellationToken);
        var departments = await maria.GetFromJsonAsync<List<DepartmentDto>>(ApiRoutes.Departments, CancellationToken);

        Assert.Equal(("maria", "Housekeeping"), (me?.UserName, me?.Department.Name));
        // The property's query filters come from the token's claims, just as from the cookie's.
        Assert.Equal(4, departments?.Count);
    }

    [Fact]
    public async Task Demo_sign_in_can_return_a_token_too()
    {
        using var client = factory.CreateCookieClient();

        using var response = await client.PostAsJsonAsync(
            $"{ApiRoutes.Auth.DemoLogin}?useTokens=true", new DemoLoginRequest { UserName = "maria" }, CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEmpty((await response.Content.ReadFromJsonAsync<BearerTokenDto>(CancellationToken))!.AccessToken);
    }

    [Fact]
    public async Task A_bad_token_or_a_token_in_an_api_query_string_is_rejected()
    {
        var token = await GetTokenAsync("maria");
        using var client = factory.CreateCookieClient();

        using var forged = new HttpRequestMessage(HttpMethod.Get, ApiRoutes.Auth.Me);
        forged.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-real-token");
        using var forgedResponse = await client.SendAsync(forged, CancellationToken);

        // Only the hub takes a token from the query string.
        using var inQuery = await client.GetAsync($"{ApiRoutes.Auth.Me}?access_token={Uri.EscapeDataString(token)}", CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, forgedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, inQuery.StatusCode);
    }

    [Fact]
    public async Task The_hub_takes_a_token_in_the_query_string()
    {
        var token = await GetTokenAsync("maria");
        var url = new Uri(factory.Server.BaseAddress, $"{ApiRoutes.Hub.TrimStart('/')}?access_token={Uri.EscapeDataString(token)}");
        await using var connection = new HubConnectionBuilder()
            .WithUrl(url, options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
            })
            .Build();

        await connection.StartAsync(CancellationToken);

        Assert.Equal(HubConnectionState.Connected, connection.State);
    }

    /// <summary>Phase 6's "Done when", from the server's side: the app's hub connection gets requests live.</summary>
    [Fact]
    public async Task Maria_signed_in_with_a_token_receives_a_request_the_moment_alex_creates_it()
    {
        var token = await GetTokenAsync("maria");
        var received = Channel.CreateUnbounded<RequestChangedEvent>();
        await using var mariaLive = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, ApiRoutes.Hub.TrimStart('/')), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();
        mariaLive.On<RequestChangedEvent>(nameof(IInnSideClient.RequestChanged), change =>
        {
            received.Writer.TryWrite(change);
            return Task.CompletedTask;
        });
        await mariaLive.StartAsync(CancellationToken);

        using var alex = await factory.CreateSignedInClientAsync("alex");
        var departments = await alex.GetFromJsonAsync<List<DepartmentDto>>(ApiRoutes.Departments, CancellationToken);
        var title = $"Room 305 early check-in at 11 ({Guid.NewGuid().ToString("N")[..8]})";
        using var created = await alex.PostAsJsonAsync(ApiRoutes.Requests.Prefix, new CreateRequestDto
        {
            DepartmentId = departments!.Single(d => d.Name == "Housekeeping").Id,
            Title = title,
            Priority = RequestPriority.Urgent,
        }, CancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        await foreach (var change in received.Reader.ReadAllAsync(timeout.Token))
        {
            if (change.Request.Title == title)
            {
                Assert.Equal(RequestChange.Created, change.Change);
                return;
            }
        }
    }

    private async Task<string> GetTokenAsync(string userName)
    {
        using var client = factory.CreateCookieClient();
        using var response = await client.PostAsJsonAsync(
            $"{ApiRoutes.Auth.Login}?useTokens=true",
            new LoginRequest { UserName = userName, Password = DemoData.Password },
            CancellationToken);
        return (await response.ReadOkAsync<BearerTokenDto>()).AccessToken;
    }

    /// <summary>A client with no cookies that sends <paramref name="userName"/>'s token on every request.</summary>
    private async Task<HttpClient> CreateTokenClientAsync(string userName)
    {
        var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await GetTokenAsync(userName));
        return client;
    }
}
