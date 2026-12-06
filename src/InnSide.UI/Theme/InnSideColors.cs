namespace InnSide.UI.Theme;

/// <summary>
/// Color tokens from docs/DESIGN.md. The same values are exposed to CSS as
/// <c>--innside-*</c> custom properties in wwwroot/app.css.
/// </summary>
public static class InnSideColors
{
    // Primary Brand - Lavender
    public const string Primary = "#8874A5";
    public const string PrimaryDark = "#65537F";
    public const string PrimaryTint = "#E9E0F2";

    // Secondary Brand - Sage Green
    public const string Secondary = "#A6B69B";
    public const string SecondaryDark = "#52694A";
    public const string SecondaryTint = "#DCE6D6";

    // Backgrounds and Surfaces
    public const string Background = "#F8F5EE";
    public const string Surface = "#FFFFFF";
    public const string Border = "#E4DFD7";
    public const string Divider = "#EEEAE3";
    public const string InputBorder = "#CCC7C1";

    // Text and Icons
    public const string Text = "#414840";
    public const string TextSecondary = "#555B53";
    public const string TextMuted = "#6C7369";
    public const string IconMuted = "#969D93";

    // Danger and Urgent
    public const string Danger = "#A63838";
    public const string UrgentText = "#A63838";
    public const string UrgentTint = "#F8E1DF";

    // Must Read and Warning
    public const string MustReadText = "#80601F";
    public const string MustReadTint = "#F8EED6";
    public const string MustReadBorder = "#DDC58C";

    // Success
    public const string SuccessText = "#3E6545";
    public const string SuccessTint = "#DFEBDD";

    // Information
    public const string InfoText = "#3E5F8A";
    public const string InfoTint = "#E2EAF6";

    // Warm Gold Accent
    public const string Brass = "#C5A46D";
}
