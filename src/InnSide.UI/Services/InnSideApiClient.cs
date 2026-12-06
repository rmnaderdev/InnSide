using System.Net;
using System.Net.Http.Json;
using InnSide.Contracts;
using InnSide.Contracts.Auth;
using InnSide.Contracts.Properties;

namespace InnSide.UI.Services;

/// <summary>
/// The typed client for the InnSide API. Components call this instead of using HttpClient directly,
/// so the web and MAUI hosts share it and only differ in how the HttpClient is set up.
/// </summary>
public sealed class InnSideApiClient(HttpClient http)
{
    /// <summary>Signs in with a username and password. Returns false for a wrong username or password.</summary>
    public async Task<bool> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync(ApiRoutes.Auth.Login, request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            return false;
        }

        response.EnsureSuccessStatusCode();
        return true;
    }

    /// <summary>Signs in as a demo user without a password. Returns false when demo mode is off.</summary>
    public async Task<bool> DemoLoginAsync(string userName, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync(
            ApiRoutes.Auth.DemoLogin, new DemoLoginRequest { UserName = userName }, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        response.EnsureSuccessStatusCode();
        return true;
    }

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsync(ApiRoutes.Auth.Logout, content: null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>The signed-in user, or null when nobody is signed in.</summary>
    public Task<CurrentUserDto?> GetCurrentUserAsync(CancellationToken cancellationToken = default) =>
        GetOrDefaultAsync<CurrentUserDto>(ApiRoutes.Auth.Me, HttpStatusCode.Unauthorized, cancellationToken);

    /// <summary>The demo accounts for the sign-in page, or null when demo mode is off.</summary>
    public Task<DemoAccountsDto?> GetDemoAccountsAsync(CancellationToken cancellationToken = default) =>
        GetOrDefaultAsync<DemoAccountsDto>(ApiRoutes.Auth.DemoAccounts, HttpStatusCode.NotFound, cancellationToken);

    public async Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<List<DepartmentDto>>(ApiRoutes.Departments, cancellationToken) ?? [];

    public async Task<IReadOnlyList<LocationDto>> GetLocationsAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<List<LocationDto>>(ApiRoutes.Locations, cancellationToken) ?? [];

    private async Task<T?> GetOrDefaultAsync<T>(string uri, HttpStatusCode missingStatus, CancellationToken cancellationToken)
        where T : class
    {
        using var response = await http.GetAsync(uri, cancellationToken);
        if (response.StatusCode == missingStatus)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
    }
}
