using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using InnSide.Contracts;
using InnSide.UI.Services;

namespace InnSide.Maui;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        // Android restores an activity with the intent it first had, and that tap was already handled.
        if (savedInstanceState is null)
        {
            OpenTappedNotification(Intent);
        }
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        OpenTappedNotification(intent);
    }

    /// <summary>Tapping a notification starts the app with the message's data as extras.</summary>
    private static void OpenTappedNotification(Intent? intent) =>
        IPlatformApplication.Current?.Services.GetRequiredService<NotificationTaps>()
            .Open(intent?.GetStringExtra(PushNotifications.PathKey));
}
