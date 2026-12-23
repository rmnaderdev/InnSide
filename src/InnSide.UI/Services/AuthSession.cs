using System.Security.Claims;
using InnSide.Contracts.Auth;
using InnSide.Contracts.Realtime;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace InnSide.UI.Services;

/// <summary>
/// Who is signed in. Blazor's authorization components read it as the
/// <see cref="AuthenticationStateProvider"/>; pages read <see cref="CurrentUser"/> for
/// the user's name, department and property.
/// </summary>
public sealed class AuthSession(InnSideApiClient api, RealtimeClient realtime, PushRegistration push, NavigationManager navigation)
    : AuthenticationStateProvider, IDisposable
{
    private static readonly AuthenticationState Anonymous = new(new ClaimsPrincipal(new ClaimsIdentity()));

    // After a demo reset, everything this client holds is stale: start over from Home.
    private readonly IDisposable _demoReset = realtime.On(nameof(IInnSideClient.DemoDataReset), () =>
    {
        navigation.NavigateTo("", forceLoad: true);
        return Task.CompletedTask;
    });

    private Task<AuthenticationState>? _state;

    /// <summary>The signed-in user. Set whenever the authentication state is authenticated.</summary>
    public CurrentUserDto? CurrentUser { get; private set; }

    public override Task<AuthenticationState> GetAuthenticationStateAsync() => _state ??= LoadAsync();

    /// <summary>Signs in and loads the user. Returns false for a wrong username or password.</summary>
    public async Task<bool> SignInAsync(LoginRequest request)
    {
        if (!await api.LoginAsync(request))
        {
            return false;
        }

        return await ReloadAsync();
    }

    /// <summary>Signs in as a demo user. Returns false when demo mode is off.</summary>
    public async Task<bool> DemoSignInAsync(string userName)
    {
        if (!await api.DemoLoginAsync(userName))
        {
            return false;
        }

        return await ReloadAsync();
    }

    /// <summary>
    /// Signs out and reloads the app on the sign-in page. The full reload clears all client state
    /// (badges, cached data, the realtime connection) before the next person signs in on a shared
    /// device. It deliberately doesn't raise AuthenticationStateChanged first: that would make the
    /// router redirect to sign-in with the current page as the return URL, and the next user would
    /// land on the previous user's page.
    /// </summary>
    public async Task SignOutAsync()
    {
        // The hub connection carries this user's identity and groups, so it ends with the session.
        await realtime.StopAsync();
        await push.RemoveAsync();
        await api.LogoutAsync();
        navigation.NavigateTo("login", forceLoad: true);
    }

    public void Dispose() => _demoReset.Dispose();

    private async Task<bool> ReloadAsync()
    {
        _state = LoadAsync();
        NotifyAuthenticationStateChanged(_state);
        await _state;
        return CurrentUser is not null;
    }

    private async Task<AuthenticationState> LoadAsync()
    {
        try
        {
            CurrentUser = await api.GetCurrentUserAsync();
        }
        catch (HttpRequestException)
        {
            // The server can't be reached. Treat it as signed out; the sign-in page shows the error on retry.
            CurrentUser = null;
        }

        return CurrentUser is null ? Anonymous : new AuthenticationState(CreatePrincipal(CurrentUser));
    }

    private static ClaimsPrincipal CreatePrincipal(CurrentUserDto user) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.UserName),
            ],
            authenticationType: "InnSide"));
}
