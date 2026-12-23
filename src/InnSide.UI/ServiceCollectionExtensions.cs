using InnSide.UI.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using MudBlazor;
using MudBlazor.Services;

namespace InnSide.UI;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the services every InnSide UI host needs (web WebAssembly client and MAUI):
    /// MudBlazor, the API client pointed at <paramref name="apiBaseAddress"/>, auth state,
    /// the realtime connection, the property clock, and the session-wide alert services.
    /// </summary>
    public static IServiceCollection AddInnSideUI(this IServiceCollection services, Uri apiBaseAddress)
    {
        services.AddMudServices(config =>
        {
            config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomCenter;
            config.SnackbarConfiguration.PreventDuplicates = false;
            config.SnackbarConfiguration.ShowCloseIcon = true;
        });

        // The MAUI host registers an ITokenStorage and signs in for bearer tokens; the browser uses its cookie.
        services.AddScoped(sp => new ApiCredentials(sp.GetService<ITokenStorage>()));
        services.AddScoped(sp =>
        {
            var credentials = sp.GetRequiredService<ApiCredentials>();
            return credentials.UsesTokens
                ? new HttpClient(new BearerTokenHandler(credentials) { InnerHandler = new HttpClientHandler() }) { BaseAddress = apiBaseAddress }
                : new HttpClient { BaseAddress = apiBaseAddress };
        });
        services.AddScoped<InnSideApiClient>();

        services.AddAuthorizationCore();
        services.AddCascadingAuthenticationState();
        services.AddScoped<AuthSession>();
        services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<AuthSession>());

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<PropertyClock>();
        services.AddScoped<PropertyCatalog>();
        services.AddScoped<RealtimeClient>();
        services.AddScoped<NavBadges>();
        services.AddScoped<ToastService>();
        services.AddScoped<RequestAlerts>();
        services.AddScoped<ShiftLogAlerts>();
        services.AddScoped<MessageAlerts>();
        services.AddScoped<NewRequestLauncher>();

        // Only the MAUI host registers an IPushPlatform.
        services.AddScoped(sp => new PushRegistration(
            sp.GetRequiredService<InnSideApiClient>(),
            sp.GetService<IPushPlatform>(),
            sp.GetRequiredService<ILogger<PushRegistration>>()));
        services.AddSingleton<NotificationTaps>();

        return services;
    }
}
