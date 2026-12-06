using System.Security.Claims;
using InnSide.Contracts;
using InnSide.Contracts.ShiftLog;
using Microsoft.AspNetCore.Http.HttpResults;

namespace InnSide.Web.Features.ShiftLog;

public static class ShiftLogEndpoints
{
    public static IEndpointRouteBuilder MapShiftLogEndpoints(this IEndpointRouteBuilder app)
    {
        var notes = app.MapGroup(ApiRoutes.ShiftNotes.Prefix).RequireAuthorization().WithTags("Shift log");

        notes.MapGet("/", GetLogAsync);
        notes.MapGet("/must-read", GetMustReadAsync);
        notes.MapPost("/", CreateAsync);
        notes.MapPost("/{id:guid}/acknowledge", AcknowledgeAsync);

        return app;
    }

    private static Task<List<ShiftNoteDto>> GetLogAsync(
        DateOnly? date, int? days, string? shift, Guid? departmentId, ShiftLogService service, CancellationToken cancellationToken) =>
        service.GetLogAsync(new ShiftNoteQuery(date, days, shift, departmentId), cancellationToken);

    private static Task<List<ShiftNoteDto>> GetMustReadAsync(
        ClaimsPrincipal user, ShiftLogService service, CancellationToken cancellationToken) =>
        service.GetMustReadAsync(user, cancellationToken);

    private static async Task<Results<Created<ShiftNoteDto>, ProblemHttpResult>> CreateAsync(
        CreateShiftNoteDto input, ClaimsPrincipal user, ShiftLogService service, CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(user, input, cancellationToken);
        return result.Value is { } note
            ? TypedResults.Created(ApiRoutes.ShiftNotes.Prefix, note)
            : result.Failure!.ToProblem();
    }

    private static async Task<Results<Ok<ShiftNoteDto>, ProblemHttpResult>> AcknowledgeAsync(
        Guid id, ClaimsPrincipal user, ShiftLogService service, CancellationToken cancellationToken) =>
        (await service.AcknowledgeAsync(user, id, cancellationToken)).ToHttpResult();
}
