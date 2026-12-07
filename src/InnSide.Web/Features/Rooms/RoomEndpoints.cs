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
        string number, PostRoomUpdateDto input, ClaimsPrincipal user, RoomService service, CancellationToken cancellationToken) =>
        (await service.PostUpdateAsync(user, number, input, cancellationToken)).ToOk();
}
