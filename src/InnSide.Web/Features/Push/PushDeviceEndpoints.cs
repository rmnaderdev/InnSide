using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using InnSide.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace InnSide.Web.Features.Push;

public static class PushDeviceEndpoints
{
    public static IEndpointRouteBuilder MapPushDeviceEndpoints(this IEndpointRouteBuilder app)
    {
        var devices = app.MapGroup(ApiRoutes.PushDevices.Prefix).RequireAuthorization().WithTags("Push");
        devices.MapPut("/{installationId}", RegisterAsync);
        devices.MapDelete("/{installationId}", RemoveAsync);

        return app;
    }

    private static async Task<NoContent> RegisterAsync(
        [MaxLength(PushDevice.InstallationIdMaxLength)] string installationId,
        ClaimsPrincipal user,
        PushDeviceService devices,
        CancellationToken cancellationToken)
    {
        await devices.RegisterAsync(user, installationId, cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> RemoveAsync(
        string installationId, ClaimsPrincipal user, PushDeviceService devices, CancellationToken cancellationToken)
    {
        await devices.RemoveAsync(user, installationId, cancellationToken);
        return TypedResults.NoContent();
    }
}
