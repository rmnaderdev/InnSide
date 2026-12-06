using InnSide.UI;
using Microsoft.Extensions.Logging;

namespace InnSide.Maui;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
            });

        builder.Services.AddMauiBlazorWebView();

        // Placeholder until Phase 6 points the app at the deployed URL (or a dev tunnel)
        // and adds bearer-token auth.
        builder.Services.AddInnSideUI(new Uri("https://localhost:7174/"));

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
