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
        return result.Request is { } request
            ? TypedResults.Created(ApiRoutes.Requests.ByNumber(request.Request.Number), request)
            : ToProblem(result.Failure!);
    }

    private static async Task<Results<Ok<RequestDetailDto>, ProblemHttpResult>> ClaimAsync(
        int number, ClaimsPrincipal user, RequestService service, CancellationToken cancellationToken) =>
        ToResult(await service.ClaimAsync(user, number, cancellationToken));

    private static async Task<Results<Ok<RequestDetailDto>, ProblemHttpResult>> CompleteAsync(
        int number, ClaimsPrincipal user, RequestService service, CancellationToken cancellationToken) =>
        ToResult(await service.CompleteAsync(user, number, cancellationToken));

    private static async Task<Results<Ok<RequestDetailDto>, ProblemHttpResult>> CancelAsync(
        int number, ClaimsPrincipal user, RequestService service, CancellationToken cancellationToken) =>
        ToResult(await service.CancelAsync(user, number, cancellationToken));

    private static async Task<Results<Ok<RequestDetailDto>, ProblemHttpResult>> AddCommentAsync(
        int number, AddRequestCommentDto input, ClaimsPrincipal user, RequestService service, CancellationToken cancellationToken) =>
        ToResult(await service.AddCommentAsync(user, number, input, cancellationToken));

    private static Results<Ok<RequestDetailDto>, ProblemHttpResult> ToResult(RequestResult result) =>
        result.Request is { } request ? TypedResults.Ok(request) : ToProblem(result.Failure!);

    /// <summary>Every failure carries a human-readable <c>detail</c> that the app shows as is.</summary>
    private static ProblemHttpResult ToProblem(RequestFailure failure) => failure.Kind switch
    {
        RequestFailureKind.Invalid => TypedResults.Problem(
            new HttpValidationProblemDetails(new Dictionary<string, string[]> { [failure.Field ?? ""] = [failure.Message] })
            {
                Status = StatusCodes.Status400BadRequest,
                Detail = failure.Message,
            }),
        RequestFailureKind.NotFound => TypedResults.Problem(failure.Message, statusCode: StatusCodes.Status404NotFound),
        RequestFailureKind.Forbidden => TypedResults.Problem(failure.Message, statusCode: StatusCodes.Status403Forbidden),
        _ => TypedResults.Problem(failure.Message, statusCode: StatusCodes.Status409Conflict),
    };
}
