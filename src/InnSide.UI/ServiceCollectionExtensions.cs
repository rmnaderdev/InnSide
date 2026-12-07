using InnSide.UI.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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

        services.AddScoped(_ => new HttpClient { BaseAddress = apiBaseAddress });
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

        return services;
    }
}
