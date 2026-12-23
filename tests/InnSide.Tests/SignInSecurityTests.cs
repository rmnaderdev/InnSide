using System.Net;
using System.Net.Http.Json;
using InnSide.Contracts;
using InnSide.Contracts.Auth;
using InnSide.Tests.Infrastructure;
using InnSide.Web.Data.Seed;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace InnSide.Tests;

/// <summary>
/// The demo users' password setting, and lockout. These change accounts, so each test runs its own
/// copy of the app on its own database instead of touching the users other tests sign in as.
/// </summary>
public sealed class SignInSecurityTests(InnSideAppFactory factory)
{
    private const string NewPassword = "Another-Password-1";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Setting_a_demo_password_replaces_the_public_one_and_removing_the_setting_keeps_it()
    {
        const string database = "demo_password";

        await using (var before = StartApp(database))
        {
            Assert.Equal(HttpStatusCode.NoContent, await SignInAsync(before, "jordan", DemoData.Password));
        }

        await using (var changed = StartApp(database, ("Demo:Password", NewPassword)))
        {
            foreach (var user in DemoData.Users)
            {
                Assert.Equal(HttpStatusCode.Unauthorized, await SignInAsync(changed, user.UserName, DemoData.Password));
                Assert.Equal(HttpStatusCode.NoContent, await SignInAsync(changed, user.UserName, NewPassword));
            }
        }

        // Losing the setting must not bring the public password back.
        await using var after = StartApp(database);
        Assert.Equal(HttpStatusCode.Unauthorized, await SignInAsync(after, "jordan", DemoData.Password));
        Assert.Equal(HttpStatusCode.NoContent, await SignInAsync(after, "jordan", NewPassword));
    }

    [Fact]
    public async Task With_demo_mode_off_five_wrong_passwords_lock_the_account()
    {
        await using var app = StartApp("lockout", ("Demo:Enabled", "false"));

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await SignInAsync(app, "jordan", "wrong"));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, await SignInAsync(app, "jordan", "wrong"));

        // Even the right password has to wait, but other accounts are unaffected.
        Assert.Equal(HttpStatusCode.TooManyRequests, await SignInAsync(app, "jordan", DemoData.Password));
        Assert.Equal(HttpStatusCode.NoContent, await SignInAsync(app, "maria", DemoData.Password));
    }

    [Fact]
    public async Task In_demo_mode_wrong_passwords_never_lock_an_account()
    {
        for (var attempt = 1; attempt <= 6; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await SignInAsync(factory, "sam", "wrong"));
        }

        Assert.Equal(HttpStatusCode.NoContent, await SignInAsync(factory, "sam", DemoData.Password));
    }

    private WebApplicationFactory<Program> StartApp(string database, params (string Key, string Value)[] settings)
    {
        var connection = new NpgsqlConnectionStringBuilder(
            factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("innsidedb"))
        {
            Database = database,
        };

        return factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:innsidedb", connection.ConnectionString);
            builder.UseSetting("ConnectionStrings:redis", "");
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }
        });
    }

    private static async Task<HttpStatusCode> SignInAsync(WebApplicationFactory<Program> app, string userName, string password)
    {
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var response = await client.PostAsJsonAsync(
            ApiRoutes.Auth.Login, new LoginRequest { UserName = userName, Password = password }, CancellationToken);
        return response.StatusCode;
    }
}
