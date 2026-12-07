using System.Security.Claims;
using InnSide.Contracts;
using InnSide.Contracts.Requests;
using Microsoft.AspNetCore.Http.HttpResults;

namespace InnSide.Web.Features.Requests;

public static class RequestEndpoints
{
    public static IEndpointRouteBuilder MapRequestEndpoints(this IEndpointRouteBuilder app)
    {
        var requests = app.MapGroup(ApiRoutes.Requests.Prefix).RequireAuthorization().WithTags("Requests");

        requests.MapGet("/department", GetDepartmentQueueAsync);
        requests.MapGet("/mine", GetMineAsync);
        requests.MapGet("/{number:int}", GetAsync);
        requests.MapPost("/", CreateAsync);
        requests.MapPost("/{number:int}/claim", ClaimAsync);
        requests.MapPost("/{number:int}/complete", CompleteAsync);
        requests.MapPost("/{number:int}/cancel", CancelAsync);
        requests.MapPost("/{number:int}/comments", AddCommentAsync);

        return app;
    }

    private static Task<List<RequestSummaryDto>> GetDepartmentQueueAsync(
        ClaimsPrincipal user, RequestService service, CancellationToken cancellationToken) =>
        service.GetDepartmentQueueAsync(user, cancellationToken);

    private static Task<List<RequestSummaryDto>> GetMineAsync(
        ClaimsPrincipal user, RequestService service, CancellationToken cancellationToken) =>
        service.GetSentByAsync(user, cancellationToken);

    private static async Task<Results<Ok<RequestDetailDto>, NotFound>> GetAsync(
        int number, RequestService service, CancellationToken cancellationToken) =>
        await service.GetAsync(number, cancellationToken) is { } request
            ? TypedResults.Ok(request)
            : TypedResults.NotFound();

    private static async Task<Results<Created<RequestDetailDto>, ProblemHttpResult>> CreateAsync(
        CreateRequestDto input, ClaimsPrincipal user, RequestService service, CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(user, input, cancellationToken);
        return result.Value is { } request
            ? TypedResults.Created(ApiRoutes.Requests.ByNumber(request.Request.Number), request)
            : result.Failure!.ToProblem();
    }

    private static async Task<Results<Ok<RequestDetailDto>, ProblemHttpResult>> ClaimAsync(
        int number, ClaimsPrincipal user, RequestService service, CancellationToken cancellationToken) =>
        (await service.ClaimAsync(user, number, cancellationToken)).ToOk();

    private static async Task<Results<Ok<RequestDetailDto>, ProblemHttpResult>> CompleteAsync(
        int number, ClaimsPrincipal user, RequestService service, CancellationToken cancellationToken) =>
        (await service.CompleteAsync(user, number, cancellationToken)).ToOk();

    private static async Task<Results<Ok<RequestDetailDto>, ProblemHttpResult>> CancelAsync(
        int number, ClaimsPrincipal user, RequestService service, CancellationToken cancellationToken) =>
        (await service.CancelAsync(user, number, cancellationToken)).ToOk();

    private static async Task<Results<Ok<RequestDetailDto>, ProblemHttpResult>> AddCommentAsync(
        int number, AddRequestCommentDto input, ClaimsPrincipal user, RequestService service, CancellationToken cancellationToken) =>
        (await service.AddCommentAsync(user, number, input, cancellationToken)).ToOk();
}
