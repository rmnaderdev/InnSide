using System.Security.Claims;
using InnSide.Contracts;
using InnSide.Contracts.ShiftLog;
using Microsoft.AspNetCore.Http.HttpResults;

namespace InnSide.Web.Features.ShiftLog;

public static class ShiftNoteEndpoints
{
    public static IEndpointRouteBuilder MapShiftNoteEndpoints(this IEndpointRouteBuilder app)
    {
        var notes = app.MapGroup(ApiRoutes.ShiftNotes.Prefix).RequireAuthorization().WithTags("Shift log");

        notes.MapGet("/", GetLogAsync);
        notes.MapGet("/must-read", GetMustReadAsync);
        notes.MapPost("/", CreateAsync);
        notes.MapPost("/{id:guid}/acknowledge", AcknowledgeAsync);

        return app;
    }

    private static Task<List<ShiftNoteDto>> GetLogAsync(
        DateTimeOffset? since,
        DateOnly? date,
        string? shift,
        Guid? departmentId,
        ShiftNoteService service,
        CancellationToken cancellationToken) =>
        service.GetLogAsync(new ShiftLogFilter(since, date, shift, departmentId), cancellationToken);

    private static Task<List<ShiftNoteDto>> GetMustReadAsync(
        ClaimsPrincipal user, ShiftNoteService service, CancellationToken cancellationToken) =>
        service.GetMustReadAsync(user, cancellationToken);

    private static async Task<Results<Ok<ShiftNoteDto>, ProblemHttpResult>> CreateAsync(
        CreateShiftNoteDto input, ClaimsPrincipal user, ShiftNoteService service, CancellationToken cancellationToken) =>
        (await service.CreateAsync(user, input, cancellationToken)).ToOk();

    private static async Task<Results<Ok<ShiftNoteDto>, ProblemHttpResult>> AcknowledgeAsync(
        Guid id, ClaimsPrincipal user, ShiftNoteService service, CancellationToken cancellationToken) =>
        (await service.AcknowledgeAsync(user, id, cancellationToken)).ToOk();
}
