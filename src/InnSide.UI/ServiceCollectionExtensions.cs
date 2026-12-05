using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace InnSide.UI;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the services every InnSide UI host needs (web WebAssembly client and MAUI).
    /// Host-specific pieces, such as the API base address and auth, are added by each host.
    /// </summary>
    public static IServiceCollection AddInnSideUI(this IServiceCollection services)
    {
        services.AddMudServices(config =>
        {
            config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomCenter;
            config.SnackbarConfiguration.PreventDuplicates = false;
            config.SnackbarConfiguration.ShowCloseIcon = true;
        });

        return services;
    }
}
