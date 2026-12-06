using System.Net;
using System.Net.Http.Json;
using InnSide.Contracts;
using InnSide.Contracts.Auth;
using InnSide.Web.Data.Seed;
using Microsoft.AspNetCore.Mvc.Testing;

namespace InnSide.Tests.Infrastructure;

public static class SignInExtensions
{
    /// <summary>A client that keeps cookies and doesn't follow redirects, so tests see 302s and 401s as they are.</summary>
    public static HttpClient CreateCookieClient(this InnSideAppFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    /// <summary>A cookie client already signed in as <paramref name="userName"/>.</summary>
    public static async Task<HttpClient> CreateSignedInClientAsync(
        this InnSideAppFactory factory, string userName, string password = DemoData.Password)
    {
        var client = factory.CreateCookieClient();
        using var response = await client.PostAsJsonAsync(
            ApiRoutes.Auth.Login,
            new LoginRequest { UserName = userName, Password = password },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        return client;
    }

    /// <summary>Signs in and returns the sign-in cookie as a <c>Cookie</c> header value, for clients that can't share a cookie jar.</summary>
    public static async Task<string> GetSignInCookieAsync(
        this InnSideAppFactory factory, string userName, string password = DemoData.Password)
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var response = await client.PostAsJsonAsync(
            ApiRoutes.Auth.Login,
            new LoginRequest { UserName = userName, Password = password },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var cookies = response.Headers.GetValues("Set-Cookie").Select(header => header.Split(';', 2)[0]);
        return string.Join("; ", cookies);
    }
}
