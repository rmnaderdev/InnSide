using System.Security.Claims;
using InnSide.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace InnSide.Web.Features.Demo;

public static class DemoEndpoints
{
    public static IEndpointRouteBuilder MapDemoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost(ApiRoutes.Demo.Reset, ResetAsync).RequireAuthorization().WithTags("Demo");
        return app;
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> ResetAsync(
        ClaimsPrincipal user, DemoResetService service, CancellationToken cancellationToken) =>
        await service.ResetAsync(user, cancellationToken) is { } failure
            ? failure.ToProblem()
            : TypedResults.NoContent();
}
