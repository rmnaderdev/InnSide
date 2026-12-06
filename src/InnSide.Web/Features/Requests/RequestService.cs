using System.Security.Claims;
using InnSide.Contracts.Realtime;
using InnSide.Contracts.Requests;
using InnSide.Web.Data;
using InnSide.Web.Features.Auth;
using InnSide.Web.Features.Properties;
using InnSide.Web.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InnSide.Web.Features.Requests;

/// <summary>
/// Creates requests and moves them through Open → In progress → Done (or Cancelled), then tells
/// everyone at the property over the hub. Who may do what:
/// <list type="bullet">
/// <item>Anyone can create a request for any department, and comment on any request.</item>
/// <item>Claim: someone in the request's department, or a manager.</item>
/// <item>Complete: whoever claimed it, or a manager.</item>
/// <item>Cancel: the creator, while it's Open or In progress.</item>
/// </list>
/// </summary>
public sealed class RequestService(
    InnSideDbContext db,
    IHubContext<InnSideHub, IInnSideClient> hub,
    TimeProvider time,
    ILogger<RequestService> logger)
{
    /// <summary>A property's first request is R-1001.</summary>
    private const int FirstNumber = 1001;

    private const int MaxNumberAttempts = 10;

    /// <summary>The user's department queue: open and in progress, plus what was done today.</summary>
    public async Task<List<RequestSummaryDto>> GetDepartmentQueueAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var departmentId = user.GetDepartmentId();
        var startOfToday = await StartOfTodayAsync(user, cancellationToken);

        var requests = await db.Requests.AsNoTracking()
            .WithSummaryData()
            .Where(r => r.DepartmentId == departmentId
                && (r.Status == RequestStatus.Open
                    || r.Status == RequestStatus.InProgress
                    || (r.Status == RequestStatus.Done && r.CompletedAt >= startOfToday)))
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);

        return requests.ConvertAll(r => r.ToSummaryDto());
    }

    /// <summary>Requests the user sent: open and in progress, plus what was closed today.</summary>
    public async Task<List<RequestSummaryDto>> GetSentByAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        var startOfToday = await StartOfTodayAsync(user, cancellationToken);

        var requests = await db.Requests.AsNoTracking()
            .WithSummaryData()
            .Where(r => r.CreatedById == userId
                && (r.Status == RequestStatus.Open
                    || r.Status == RequestStatus.InProgress
                    || r.CompletedAt >= startOfToday
                    || r.CancelledAt >= startOfToday))
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);

        return requests.ConvertAll(r => r.ToSummaryDto());
    }

    /// <summary>Any request at the user's property, or null if there's no such number.</summary>
    public async Task<RequestDetailDto?> GetAsync(int number, CancellationToken cancellationToken)
    {
        var request = await db.Requests.AsNoTracking()
            .WithDetailData()
            .SingleOrDefaultAsync(r => r.Number == number, cancellationToken);

        return request?.ToDetailDto();
    }

    public async Task<RequestResult> CreateAsync(ClaimsPrincipal user, CreateRequestDto input, CancellationToken cancellationToken)
    {
        var (request, failure) = await AddNewAsync(user, input, cancellationToken);
        if (request is null)
        {
            return failure!;
        }

        await SaveNewAsync(request, cancellationToken);
        return await PublishCreatedAsync(request, user, cancellationToken);
    }

    /// <summary>
    /// Checks a new request and adds it to the context without saving, so a caller can save it
    /// together with its own changes through <see cref="SaveNewAsync"/>, then call
    /// <see cref="PublishCreatedAsync"/>. Returns the failure instead when the input is invalid.
    /// </summary>
    internal async Task<(Request? Request, RequestResult? Failure)> AddNewAsync(
        ClaimsPrincipal user, CreateRequestDto input, CancellationToken cancellationToken)
    {
        var department = await db.Departments.SingleOrDefaultAsync(d => d.Id == input.DepartmentId, cancellationToken);
        if (department is null)
        {
            return (null, RequestResult.Invalid(nameof(CreateRequestDto.DepartmentId), "Choose who it's for."));
        }

        if (input.LocationId is { } locationId && !await db.Locations.AnyAsync(l => l.Id == locationId, cancellationToken))
        {
            return (null, RequestResult.Invalid(nameof(CreateRequestDto.LocationId), "Choose a room or area from the list."));
        }

        var request = new Request
        {
            OrganizationId = department.OrganizationId,
            PropertyId = department.PropertyId,
            Title = input.Title.Trim(),
            Details = string.IsNullOrWhiteSpace(input.Details) ? null : input.Details.Trim(),
            Priority = input.Priority,
            Status = RequestStatus.Open,
            DepartmentId = department.Id,
            LocationId = input.LocationId,
            CreatedById = user.GetUserId(),
            CreatedAt = time.GetUtcNow(),
        };
        db.Requests.Add(request);

        return (request, null);
    }

    /// <summary>Tells the property about a request saved with <see cref="SaveNewAsync"/>.</summary>
    internal Task<RequestResult> PublishCreatedAsync(Request request, ClaimsPrincipal user, CancellationToken cancellationToken) =>
        PublishAsync(request.Id, RequestChange.Created, user, cancellationToken);

    public async Task<RequestResult> ClaimAsync(ClaimsPrincipal user, int number, CancellationToken cancellationToken)
    {
        var request = await db.Requests
            .Include(r => r.Department)
            .Include(r => r.ClaimedBy)
            .SingleOrDefaultAsync(r => r.Number == number, cancellationToken);
        if (request is null)
        {
            return RequestResult.NotFound();
        }

        if (request.DepartmentId != user.GetDepartmentId() && !user.IsManager())
        {
            return RequestResult.Forbidden($"Only {request.Department.Name} can claim this request.");
        }

        if (request.Status != RequestStatus.Open)
        {
            return RequestResult.Conflict(request.Status == RequestStatus.InProgress
                ? $"{request.ClaimedBy!.DisplayName} already claimed this request."
                : ClosedMessage(request));
        }

        request.Status = RequestStatus.InProgress;
        request.ClaimedById = user.GetUserId();
        request.ClaimedAt = time.GetUtcNow();

        return await SaveAndPublishAsync(request, RequestChange.Claimed, user, cancellationToken);
    }

    public async Task<RequestResult> CompleteAsync(ClaimsPrincipal user, int number, CancellationToken cancellationToken)
    {
        var request = await db.Requests
            .Include(r => r.ClaimedBy)
            .SingleOrDefaultAsync(r => r.Number == number, cancellationToken);
        if (request is null)
        {
            return RequestResult.NotFound();
        }

        // Whether you may complete it depends on who claimed it, so check the status first.
        if (request.Status != RequestStatus.InProgress)
        {
            return RequestResult.Conflict(request.Status == RequestStatus.Open
                ? "Claim this request before marking it done."
                : ClosedMessage(request));
        }

        var userId = user.GetUserId();
        if (request.ClaimedById != userId && !user.IsManager())
        {
            return RequestResult.Forbidden($"Only {request.ClaimedBy!.DisplayName} can mark this request done.");
        }

        request.Status = RequestStatus.Done;
        request.CompletedById = userId;
        request.CompletedAt = time.GetUtcNow();

        return await SaveAndPublishAsync(request, RequestChange.Completed, user, cancellationToken);
    }

    public async Task<RequestResult> CancelAsync(ClaimsPrincipal user, int number, CancellationToken cancellationToken)
    {
        var request = await db.Requests
            .Include(r => r.CreatedBy)
            .SingleOrDefaultAsync(r => r.Number == number, cancellationToken);
        if (request is null)
        {
            return RequestResult.NotFound();
        }

        if (request.CreatedById != user.GetUserId())
        {
            return RequestResult.Forbidden($"Only {request.CreatedBy.DisplayName} can cancel this request.");
        }

        if (!IsActive(request))
        {
            return RequestResult.Conflict(ClosedMessage(request));
        }

        request.Status = RequestStatus.Cancelled;
        request.CancelledAt = time.GetUtcNow();

        return await SaveAndPublishAsync(request, RequestChange.Cancelled, user, cancellationToken);
    }

    public async Task<RequestResult> AddCommentAsync(
        ClaimsPrincipal user, int number, AddRequestCommentDto input, CancellationToken cancellationToken)
    {
        var request = await db.Requests.SingleOrDefaultAsync(r => r.Number == number, cancellationToken);
        if (request is null)
        {
            return RequestResult.NotFound();
        }

        db.RequestComments.Add(new RequestComment
        {
            OrganizationId = request.OrganizationId,
            PropertyId = request.PropertyId,
            RequestId = request.Id,
            AuthorId = user.GetUserId(),
            Text = input.Text.Trim(),
            CreatedAt = time.GetUtcNow(),
        });
        await db.SaveChangesAsync(cancellationToken);

        return await PublishAsync(request.Id, RequestChange.Commented, user, cancellationToken);
    }

    private static bool IsActive(Request request) =>
        request.Status is RequestStatus.Open or RequestStatus.InProgress;

    private static string ClosedMessage(Request request) => request.Status == RequestStatus.Done
        ? "This request is already done."
        : "This request was cancelled.";

    private async Task<DateTimeOffset> StartOfTodayAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var propertyId = user.GetPropertyId();
        var timeZoneId = await db.Properties
            .Where(p => p.Id == propertyId)
            .Select(p => p.TimeZoneId)
            .SingleAsync(cancellationToken);

        return PropertyTime.StartOfDay(time.GetUtcNow(), timeZoneId);
    }

    /// <summary>
    /// Numbers a request from <see cref="AddNewAsync"/> one above the property's highest and saves
    /// it, with any other pending changes in the context. If someone else takes that number first,
    /// the unique index rejects the insert and it tries the next one.
    /// </summary>
    internal async Task SaveNewAsync(Request request, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var highest = await db.Requests.MaxAsync(r => (int?)r.Number, cancellationToken);
            request.Number = highest + 1 ?? FirstNumber;

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateException ex) when (attempt < MaxNumberAttempts && IsNumberTaken(ex))
            {
                logger.LogInformation("Request number {Number} was just taken; retrying.", request.Number);
            }
        }
    }

    private static bool IsNumberTaken(DbUpdateException ex) =>
        ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: RequestConfiguration.NumberIndexName,
        };

    private async Task<RequestResult> SaveAndPublishAsync(
        Request request, RequestChange change, ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else changed it (e.g. claimed it) between our read and our write.
            return RequestResult.Conflict("Someone else just updated this request. Check it and try again.");
        }

        return await PublishAsync(request.Id, change, user, cancellationToken);
    }

    /// <summary>Reloads the saved request, tells the property about it, and returns it.</summary>
    private async Task<RequestResult> PublishAsync(
        Guid requestId, RequestChange change, ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var request = await db.Requests.AsNoTracking()
            .WithDetailData()
            .SingleAsync(r => r.Id == requestId, cancellationToken);
        var detail = request.ToDetailDto();

        try
        {
            await hub.Clients.Group(HubGroups.Property(request.PropertyId))
                .RequestChanged(new RequestChangedEvent(change, user.GetUserId(), detail.Request));
        }
        catch (Exception ex)
        {
            // The change is saved; clients that miss the event catch up when they reload.
            logger.LogWarning(ex, "Couldn't push {Change} for request {Number}.", change, request.Number);
        }

        return RequestResult.Success(detail);
    }
}

public enum RequestFailureKind
{
    NotFound,
    Forbidden,
    Conflict,
    Invalid,
}

/// <param name="Field">For <see cref="RequestFailureKind.Invalid"/>: the input field at fault.</param>
public sealed record RequestFailure(RequestFailureKind Kind, string Message, string? Field = null);

/// <summary>Either the request after the change, or why the change didn't happen.</summary>
public sealed record RequestResult(RequestDetailDto? Request, RequestFailure? Failure)
{
    public static RequestResult Success(RequestDetailDto request) => new(request, null);

    public static RequestResult NotFound() =>
        new(null, new RequestFailure(RequestFailureKind.NotFound, "That request doesn't exist."));

    public static RequestResult Forbidden(string message) =>
        new(null, new RequestFailure(RequestFailureKind.Forbidden, message));

    public static RequestResult Conflict(string message) =>
        new(null, new RequestFailure(RequestFailureKind.Conflict, message));

    public static RequestResult Invalid(string field, string message) =>
        new(null, new RequestFailure(RequestFailureKind.Invalid, message, field));
}
