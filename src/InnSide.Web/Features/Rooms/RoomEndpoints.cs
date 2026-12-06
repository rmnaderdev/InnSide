using System.Security.Claims;
using InnSide.Contracts;
using InnSide.Contracts.Rooms;
using Microsoft.AspNetCore.Http.HttpResults;

namespace InnSide.Web.Features.Rooms;

public static class RoomEndpoints
{
    public static IEndpointRouteBuilder MapRoomEndpoints(this IEndpointRouteBuilder app)
    {
        var rooms = app.MapGroup(ApiRoutes.Rooms.Prefix).RequireAuthorization().WithTags("Rooms");

        rooms.MapGet("/", GetBoardAsync);
        rooms.MapGet("/{number}", GetAsync);
        rooms.MapPost("/{number}/updates", PostUpdateAsync);

        return app;
    }

    private static Task<List<RoomSummaryDto>> GetBoardAsync(RoomService service, CancellationToken cancellationToken) =>
        service.GetBoardAsync(cancellationToken);

    private static async Task<Results<Ok<RoomDetailDto>, NotFound>> GetAsync(
        string number, RoomService service, CancellationToken cancellationToken) =>
        await service.GetAsync(number, cancellationToken) is { } room
            ? TypedResults.Ok(room)
            : TypedResults.NotFound();

    private static async Task<Results<Ok<RoomUpdatePostedDto>, ProblemHttpResult>> PostUpdateAsync(
        string number, PostRoomUpdateDto input, ClaimsPrincipal user, RoomService service, CancellationToken cancellationToken)
    {
        var result = await service.PostUpdateAsync(user, number, input, cancellationToken);
        return result.Posted is { } posted ? TypedResults.Ok(posted) : ToProblem(result.Failure!);
    }

    /// <summary>Every failure carries a human-readable <c>detail</c> that the app shows as is.</summary>
    private static ProblemHttpResult ToProblem(RoomUpdateFailure failure) => failure.Kind switch
    {
        RoomUpdateFailureKind.NotFound => TypedResults.Problem(failure.Message, statusCode: StatusCodes.Status404NotFound),
        _ => TypedResults.Problem(
            new HttpValidationProblemDetails(new Dictionary<string, string[]> { [failure.Field ?? ""] = [failure.Message] })
            {
                Status = StatusCodes.Status400BadRequest,
                Detail = failure.Message,
            }),
    };
}
