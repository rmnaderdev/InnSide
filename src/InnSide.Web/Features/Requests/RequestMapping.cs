using InnSide.Contracts.Requests;
using InnSide.Web.Features.Properties;
using Microsoft.EntityFrameworkCore;

namespace InnSide.Web.Features.Requests;

internal static class RequestMapping
{
    /// <summary>Loads what <see cref="ToSummaryDto"/> reads: people, department, location and the latest comment.</summary>
    public static IQueryable<Request> WithSummaryData(this IQueryable<Request> requests) =>
        requests
            .WithPeople()
            .Include(r => r.Comments.OrderByDescending(c => c.CreatedAt).Take(1))
                .ThenInclude(c => c.Author).ThenInclude(a => a.Department);

    /// <summary>Loads what <see cref="ToDetailDto"/> reads: everything in the summary, plus every comment.</summary>
    public static IQueryable<Request> WithDetailData(this IQueryable<Request> requests) =>
        requests
            .WithPeople()
            .Include(r => r.Comments)
                .ThenInclude(c => c.Author).ThenInclude(a => a.Department);

    public static RequestSummaryDto ToSummaryDto(this Request request) => new(
        request.Id,
        request.Number,
        request.Title,
        request.Priority,
        request.Status,
        request.Department.ToDto(),
        request.Location?.ToDto(),
        request.CreatedBy.ToSummaryDto(),
        request.CreatedAt,
        request.ClaimedBy?.ToSummaryDto(),
        request.ClaimedAt,
        request.CompletedBy?.ToSummaryDto(),
        request.CompletedAt,
        request.CancelledAt,
        request.Comments.MaxBy(c => c.CreatedAt)?.ToDto());

    public static RequestDetailDto ToDetailDto(this Request request) => new(
        request.ToSummaryDto(),
        request.Details,
        request.Comments.OrderBy(c => c.CreatedAt).Select(c => c.ToDto()).ToList());

    private static RequestCommentDto ToDto(this RequestComment comment) =>
        new(comment.Id, comment.Author.ToSummaryDto(), comment.Text, comment.CreatedAt);

    private static IQueryable<Request> WithPeople(this IQueryable<Request> requests) =>
        requests
            .Include(r => r.Department)
            .Include(r => r.Location)
            .Include(r => r.CreatedBy).ThenInclude(u => u.Department)
            .Include(r => r.ClaimedBy).ThenInclude(u => u!.Department)
            .Include(r => r.CompletedBy).ThenInclude(u => u!.Department);
}
