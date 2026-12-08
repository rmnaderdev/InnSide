namespace InnSide.UI.Services;

/// <summary>
/// Where the MAUI app keeps its bearer token between launches. InnSide.UI can't use MAUI's
/// SecureStorage itself, so the MAUI host registers an implementation; the browser app registers
/// none and signs in with a cookie instead.
/// </summary>
public interface ITokenStorage
{
    Task<string?> GetAsync();

    Task SetAsync(string token);

    void Clear();
}

/// <summary>
/// How this app proves who it is to the API and the hub. The browser app uses the sign-in cookie,
/// so there's nothing to hold. The MAUI app gets a bearer token at sign-in and sends it with every
/// request (<see cref="BearerTokenHandler"/>) and on the hub connection.
/// </summary>
public sealed class ApiCredentials(ITokenStorage? storage)
{
    private string? _token;
    private bool _loaded;

    /// <summary>Whether this app signs in for a bearer token rather than a cookie.</summary>
    public bool UsesTokens => storage is not null;

    /// <summary>The bearer token, loaded from storage the first time. Null in the browser, or when signed out.</summary>
    public async ValueTask<string?> GetAccessTokenAsync()
    {
        if (storage is null)
        {
            return null;
        }

        if (!_loaded)
        {
            _token = await storage.GetAsync();
            _loaded = true;
        }

        return _token;
    }

    public async Task SetAsync(string token)
    {
        _token = token;
        _loaded = true;
        if (storage is not null)
        {
            await storage.SetAsync(token);
        }
    }

    /// <summary>Forgets the token: the user signed out, or it expired.</summary>
    public void Clear()
    {
        _token = null;
        _loaded = true;
        storage?.Clear();
    }
}

/// <summary>Adds the MAUI app's bearer token to every API request.</summary>
public sealed class BearerTokenHandler(ApiCredentials credentials) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (await credentials.GetAccessTokenAsync() is { } token)
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
