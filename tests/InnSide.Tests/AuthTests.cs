using System.Net;
using System.Net.Http.Json;
using InnSide.Contracts;
using InnSide.Contracts.Auth;
using InnSide.Tests.Infrastructure;
using InnSide.Web.Data.Seed;

namespace InnSide.Tests;

public sealed class AuthTests(InnSideAppFactory factory)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public static TheoryData<string, string, string, bool> DemoUsers => new()
    {
        { "alex", "Alex", "Front desk", false },
        { "maria", "Maria", "Housekeeping", false },
        { "dave", "Dave", "Maintenance", false },
        { "jordan", "Jordan", "Management", true },
        { "sam", "Sam", "Front desk", false },
    };

    [Theory]
    [MemberData(nameof(DemoUsers))]
    public async Task Each_demo_user_can_sign_in_and_gets_their_name_department_and_property(
        string userName, string displayName, string department, bool isManager)
    {
        using var client = await factory.CreateSignedInClientAsync(userName);

        var me = await client.GetFromJsonAsync<CurrentUserDto>(ApiRoutes.Auth.Me, CancellationToken);

        Assert.NotNull(me);
        Assert.Equal(userName, me.UserName);
        Assert.Equal(displayName, me.DisplayName);
        Assert.Equal(department, me.Department.Name);
        Assert.Equal(isManager, me.IsManager);
        Assert.Equal(DemoData.PropertyName, me.Property.Name);
        Assert.Equal(DemoData.TimeZoneId, me.Property.TimeZoneId);
        Assert.Equal(["Day", "Swing", "Night"], me.Property.Shifts.Select(s => s.Name));
    }

    [Fact]
    public async Task Wrong_password_is_rejected()
    {
        using var client = factory.CreateCookieClient();

        using var response = await client.PostAsJsonAsync(
            ApiRoutes.Auth.Login, new LoginRequest { UserName = "alex", Password = "wrong" }, CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Missing_username_and_password_fail_validation()
    {
        using var client = factory.CreateCookieClient();

        using var response = await client.PostAsJsonAsync(ApiRoutes.Auth.Login, new LoginRequest(), CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Current_user_requires_sign_in_and_returns_401_instead_of_redirecting()
    {
        using var client = factory.CreateCookieClient();

        using var response = await client.GetAsync(ApiRoutes.Auth.Me, CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        using var client = await factory.CreateSignedInClientAsync("maria");

        using var logout = await client.PostAsync(ApiRoutes.Auth.Logout, content: null, CancellationToken);
        using var me = await client.GetAsync(ApiRoutes.Auth.Me, CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task Demo_accounts_lists_the_five_demo_users_in_order()
    {
        using var client = factory.CreateCookieClient();

        var demo = await client.GetFromJsonAsync<DemoAccountsDto>(ApiRoutes.Auth.DemoAccounts, CancellationToken);

        Assert.NotNull(demo);
        Assert.Equal(DemoData.PropertyName, demo.PropertyName);
        Assert.Equal(["Alex", "Maria", "Dave", "Jordan", "Sam"], demo.Accounts.Select(a => a.DisplayName));
        Assert.Equal("General manager", demo.Accounts.Single(a => a.UserName == "jordan").Subtitle);
        Assert.Equal("Housekeeping", demo.Accounts.Single(a => a.UserName == "maria").Subtitle);
    }

    [Fact]
    public async Task Demo_login_signs_in_without_a_password()
    {
        using var client = factory.CreateCookieClient();

        using var login = await client.PostAsJsonAsync(
            ApiRoutes.Auth.DemoLogin, new DemoLoginRequest { UserName = "maria" }, CancellationToken);
        var me = await client.GetFromJsonAsync<CurrentUserDto>(ApiRoutes.Auth.Me, CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        Assert.Equal("maria", me?.UserName);
    }

    [Fact]
    public async Task Demo_login_only_works_for_demo_users()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var client = factory.CreateCookieClient();

        using var response = await client.PostAsJsonAsync(
            ApiRoutes.Auth.DemoLogin, new DemoLoginRequest { UserName = other.UserName }, CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/", "/login?returnUrl=%2F")]
    [InlineData("/requests", "/login?returnUrl=%2Frequests")]
    public async Task Pages_send_signed_out_visitors_to_sign_in(string page, string expectedLocation)
    {
        using var client = factory.CreateCookieClient();

        using var response = await client.GetAsync(page, CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.Equal(expectedLocation, location.IsAbsoluteUri ? location.PathAndQuery : location.OriginalString);
    }

    [Fact]
    public async Task Sign_in_page_is_public()
    {
        using var client = factory.CreateCookieClient();

        using var response = await client.GetAsync("/login", CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }
}
