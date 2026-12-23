using Microsoft.Extensions.Logging;

namespace InnSide.UI.Services;

/// <summary>
/// The phone's side of push notifications. InnSide.UI can't call Android's APIs itself, so the MAUI
/// host registers an implementation; the browser app registers none and gets no notifications.
/// </summary>
public interface IPushPlatform
{
    /// <summary>Asks the user to allow notifications, if they haven't answered yet. Returns whether they're allowed.</summary>
    Task<bool> RequestPermissionAsync();

    /// <summary>The ID the server sends this phone's notifications to, or null if push isn't set up in this build.</summary>
    Task<string?> GetInstallationIdAsync();
}

/// <summary>
/// Tells the server which phone the signed-in user is on: each time the app opens, and at sign-in. At
/// sign-out it tells the server to stop. Failures are only logged, because the app works without push.
/// </summary>
public sealed class PushRegistration(InnSideApiClient api, IPushPlatform? platform, ILogger<PushRegistration> logger)
{
    private static readonly TimeSpan SignOutTimeout = TimeSpan.FromSeconds(5);

    private Task? _registering;

    /// <summary>Registers in the background. Safe to call repeatedly; the app shell calls it once the user is signed in.</summary>
    public void EnsureStarted() => _registering ??= RegisterAsync();

    /// <summary>Stops this phone's notifications. Call it before signing out, while the server still knows the user.</summary>
    public async Task RemoveAsync()
    {
        if (platform is null)
        {
            return;
        }

        try
        {
            using var timeout = new CancellationTokenSource(SignOutTimeout);

            // Otherwise a registration that's still running could finish after this and undo it.
            await (_registering ?? Task.CompletedTask).WaitAsync(timeout.Token);

            if (await platform.GetInstallationIdAsync().WaitAsync(timeout.Token) is { } installationId)
            {
                await api.RemovePushDeviceAsync(installationId, timeout.Token);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Couldn't stop this phone's notifications.");
        }
    }

    private async Task RegisterAsync()
    {
        if (platform is null)
        {
            return;
        }

        try
        {
            if (await platform.RequestPermissionAsync() && await platform.GetInstallationIdAsync() is { } installationId)
            {
                await api.RegisterPushDeviceAsync(installationId);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Couldn't register this phone for notifications.");
        }
    }
}
