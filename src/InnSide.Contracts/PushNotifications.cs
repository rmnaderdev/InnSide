namespace InnSide.Contracts;

/// <summary>What the server and the Android app must agree on for push notifications.</summary>
public static class PushNotifications
{
    /// <summary>The Android notification channel for urgent alerts. The app creates it.</summary>
    public const string UrgentChannelId = "urgent";

    /// <summary>The data field holding the page to open when a notification is tapped.</summary>
    public const string PathKey = "path";
}
