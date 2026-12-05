using MudBlazor;

namespace InnSide.UI.Theme;

/// <summary>
/// The single MudBlazor theme used by both the web and MAUI hosts.
/// Values come from docs/DESIGN.md ("Design tokens" and "MudBlazor theme").
/// </summary>
public static class InnSideTheme
{
    private static readonly string[] InterStack = ["Inter", "system-ui", "sans-serif"];
    private static readonly string[] SpaceGroteskStack = ["Space Grotesk", "Inter", "sans-serif"];

    public static MudTheme Theme { get; } = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = InnSideColors.Primary,
            PrimaryDarken = InnSideColors.PrimaryDark,
            // DESIGN.md has no secondary brand color; keep Color.Secondary neutral
            // instead of MudBlazor's default pink.
            Secondary = InnSideColors.TextSecondary,
            Background = InnSideColors.Background,
            Surface = InnSideColors.Surface,
            AppbarBackground = InnSideColors.Surface,
            AppbarText = InnSideColors.Text,
            DrawerBackground = InnSideColors.Surface,
            DrawerText = InnSideColors.TextSecondary,
            DrawerIcon = InnSideColors.TextSecondary,
            TextPrimary = InnSideColors.Text,
            TextSecondary = InnSideColors.TextSecondary,
            LinesDefault = InnSideColors.Border,
            LinesInputs = InnSideColors.InputBorder,
            Divider = InnSideColors.Divider,
            Error = InnSideColors.Danger,
            Success = InnSideColors.SuccessText,
            Info = InnSideColors.InfoText,
            Warning = InnSideColors.MustReadText,
        },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = InterStack, FontSize = "0.9375rem", LineHeight = "1.4" },
            H4 = new H4Typography { FontFamily = SpaceGroteskStack, FontSize = "1.75rem", FontWeight = "600", LineHeight = "1.2", LetterSpacing = "-0.01em" },
            H5 = new H5Typography { FontFamily = SpaceGroteskStack, FontSize = "1.5rem", FontWeight = "600", LineHeight = "1.2", LetterSpacing = "-0.01em" },
            H6 = new H6Typography { FontFamily = SpaceGroteskStack, FontSize = "1.3125rem", FontWeight = "600", LineHeight = "1.25" },
            Subtitle1 = new Subtitle1Typography { FontFamily = InterStack, FontSize = "1.0625rem", FontWeight = "600", LineHeight = "1.3" },
            Subtitle2 = new Subtitle2Typography { FontFamily = InterStack, FontSize = "0.875rem", FontWeight = "600", LineHeight = "1.4" },
            Body1 = new Body1Typography { FontFamily = InterStack, FontSize = "0.9375rem", FontWeight = "400", LineHeight = "1.45" },
            Body2 = new Body2Typography { FontFamily = InterStack, FontSize = "0.8125rem", FontWeight = "400", LineHeight = "1.4" },
            Button = new ButtonTypography { FontFamily = InterStack, FontSize = "0.875rem", FontWeight = "600", TextTransform = "none" },
            Caption = new CaptionTypography { FontFamily = InterStack, FontSize = "0.75rem", FontWeight = "600" },
            Overline = new OverlineTypography { FontFamily = InterStack, FontSize = "0.75rem", FontWeight = "700", TextTransform = "none" },
        },
        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "12px",
        },
    };
}
