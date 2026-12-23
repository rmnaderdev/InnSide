using InnSide.UI;
using InnSide.UI.Services;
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

        // The app has no cookie jar it shares with the hub, so it signs in for a bearer token and
        // keeps it in secure storage. The server's address is set at build time (see ApiBaseAddress).
        builder.Services.AddSingleton<ITokenStorage, SecureTokenStorage>();
#if ANDROID
        builder.Services.AddSingleton<IPushPlatform, AndroidPushPlatform>();
#endif
        builder.Services.AddInnSideUI(ApiBaseAddress.FromBuild());

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
