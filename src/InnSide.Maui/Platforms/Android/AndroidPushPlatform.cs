using Android.App;
using Android.Gms.Extensions;
using Firebase;
using Firebase.Installations;
using Firebase.Messaging;
using InnSide.Contracts;
using InnSide.UI.Services;
using AndroidApp = Android.App.Application;

namespace InnSide.Maui;

/// <summary>
/// Registers this phone with Firebase. Firebase shows the notifications itself when the app isn't on
/// screen, and drops them when it is, where the live toast shows instead.
/// </summary>
internal sealed class AndroidPushPlatform : IPushPlatform
{
    public async Task<bool> RequestPermissionAsync() =>
        IsSetUp && await MainThread.InvokeOnMainThreadAsync(Permissions.RequestAsync<Permissions.PostNotifications>) == PermissionStatus.Granted;

    public async Task<string?> GetInstallationIdAsync()
    {
        if (!IsSetUp)
        {
            return null;
        }

        CreateUrgentChannel();
        await FirebaseMessaging.Instance.Register().AsAsync();
        return (await FirebaseInstallations.Instance.GetId().AsAsync<Java.Lang.String>())?.ToString();
    }

    /// <summary>False in a build without google-services.json.</summary>
    private static bool IsSetUp => FirebaseApp.GetApps(AndroidApp.Context).Count > 0;

    /// <summary>Android 8 and up only shows notifications in a channel the app has created. Creating it again does nothing.</summary>
    private static void CreateUrgentChannel()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            var channel = new NotificationChannel(PushNotifications.UrgentChannelId, "Urgent requests", NotificationImportance.High);
            NotificationManager.FromContext(AndroidApp.Context)?.CreateNotificationChannel(channel);
        }
    }
}
