using InnSide.UI.Services;

namespace InnSide.Maui;

/// <summary>Keeps the app's bearer token in the platform's secure storage (the Android Keystore), so the app opens signed in.</summary>
internal sealed class SecureTokenStorage : ITokenStorage
{
    private const string Key = "innside.access-token";

    public async Task<string?> GetAsync()
    {
        try
        {
            return await SecureStorage.Default.GetAsync(Key);
        }
        catch (Exception)
        {
            // Unreadable after a restore from backup or a key change: treat it as signed out.
            Clear();
            return null;
        }
    }

    public Task SetAsync(string token) => SecureStorage.Default.SetAsync(Key, token);

    public void Clear() => SecureStorage.Default.Remove(Key);
}
