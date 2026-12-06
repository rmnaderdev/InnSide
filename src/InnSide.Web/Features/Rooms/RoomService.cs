using System.Linq.Expressions;
using System.Security.Claims;
using InnSide.Contracts.Properties;
using InnSide.Contracts.Realtime;
using InnSide.Contracts.Requests;
using InnSide.Contracts.Rooms;
using InnSide.Web.Data;
using InnSide.Web.Features.Auth;
using InnSide.Web.Features.Requests;
using InnSide.Web.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace InnSide.Web.Features.Rooms;

/// <summary>
/// The room board and room updates. Anyone can post to any room: Housekeeping mostly posts
/// statuses, and the front desk posts notes and asks. Every update is pushed to the whole
/// property, so each open board changes live.
/// </summary>
public sealed class RoomService(
    InnSideDbContext db,
    RequestService requests,
    IHubContext<InnSideHub, IInnSideClient> hub,
    TimeProvider time,
    ILogger<RoomService> logger)
{
    /// <summary>How many of a room's updates its detail page shows.</summary>
    private const int HistoryLength = 20;

    /// <summary>Every room, in board order: by floor, then number.</summary>
    public Task<List<RoomSummaryDto>> GetBoardAsync(CancellationToken cancellationToken) =>
        GetRoomsAsync(_ => true, cancellationToken);

    /// <summary>A room with its recent updates, or null if there's no such room at the user's property.</summary>
    public async Task<RoomDetailDto?> GetAsync(string number, CancellationToken cancellationToken)
    {
        var room = (await GetRoomsAsync(l => l.Name == number, cancellationToken)).SingleOrDefault();
        return room is null ? null : new RoomDetailDto(room, await GetHistoryAsync(room.Id, cancellationToken));
    }

    /// <summary>
    /// Posts a status, a note, or both. With Needs maintenance, it can also send Maintenance a
    /// Normal request for the room, titled with the note.
    /// </summary>
    public async Task<RoomUpdateResult> PostUpdateAsync(
        ClaimsPrincipal user, string number, PostRoomUpdateDto input, CancellationToken cancellationToken)
    {
        var room = await db.Locations.SingleOrDefaultAsync(l => l.Kind == LocationKind.Room && l.Name == number, cancellationToken);
        if (room is null)
        {
            return RoomUpdateResult.NotFound();
        }

        var note = input.TrimmedNote;
        if (input.Status is null && note is null)
        {
            return RoomUpdateResult.Invalid(nameof(PostRoomUpdateDto.Status), "Choose a status or write a note.");
        }

        Department? maintenance = null;
        if (input.SendToMaintenance)
        {
            if (input.Status != RoomStatus.NeedsMaintenance)
            {
                return RoomUpdateResult.Invalid(
                    nameof(PostRoomUpdateDto.SendToMaintenance), "Only Needs maintenance can send a request to Maintenance.");
            }

            maintenance = await db.Departments.FirstOrDefaultAsync(d => d.Kind == DepartmentKind.Maintenance, cancellationToken);
            if (maintenance is null)
            {
                return RoomUpdateResult.Invalid(
                    nameof(PostRoomUpdateDto.SendToMaintenance), "There's no Maintenance department to send this to.");
            }
        }

        db.RoomUpdates.Add(new RoomUpdate
        {
            OrganizationId = room.OrganizationId,
            PropertyId = room.PropertyId,
            LocationId = room.Id,
            Status = input.Status,
            Note = note,
            AuthorId = user.GetUserId(),
            CreatedAt = time.GetUtcNow(),
        });

        RequestSummaryDto? maintenanceRequest = null;
        if (maintenance is null)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        else
        {
            // Creating the request saves this context, so the room update and the request are
            // saved together or not at all. It also tells Maintenance about the new request.
            var created = await requests.CreateAsync(user, new CreateRequestDto
            {
                DepartmentId = maintenance.Id,
                LocationId = room.Id,
                Title = input.MaintenanceRequestTitle,
                Priority = RequestPriority.Normal,
            }, cancellationToken);

            if (created.Failure is { } failure)
            {
                return RoomUpdateResult.Invalid(failure.Field ?? "", failure.Message);
            }

            maintenanceRequest = created.Request!.Request;
        }

        return await PublishAsync(room, maintenanceRequest, cancellationToken);
    }

    /// <summary>
    /// Rooms with their current status and latest update. A note-only update leaves the status as
    /// it was, so the status comes from the latest update that has one.
    /// </summary>
    private async Task<List<RoomSummaryDto>> GetRoomsAsync(
        Expression<Func<Location, bool>> filter, CancellationToken cancellationToken)
    {
        var rooms = await db.Locations.AsNoTracking()
            .Where(l => l.Kind == LocationKind.Room)
            .Where(filter)
            .OrderBy(l => l.SortOrder)
            .Select(l => new
            {
                Room = l,
                Status = db.RoomUpdates
                    .Where(u => u.LocationId == l.Id && u.Status != null)
                    .OrderByDescending(u => u.CreatedAt)
                    .Select(u => u.Status)
                    .FirstOrDefault(),
                LatestUpdateId = db.RoomUpdates
                    .Where(u => u.LocationId == l.Id)
                    .OrderByDescending(u => u.CreatedAt)
                    .Select(u => (Guid?)u.Id)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var latestIds = rooms.Select(r => r.LatestUpdateId).OfType<Guid>().ToList();
        var latestUpdates = await db.RoomUpdates.AsNoTracking()
            .Include(u => u.Author).ThenInclude(a => a.Department)
            .Where(u => latestIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, cancellationToken);

        return rooms.ConvertAll(r => new RoomSummaryDto(
            r.Room.Id,
            r.Room.Name,
            r.Room.Floor ?? 0,
            r.Status ?? RoomStatus.NotStarted,
            r.LatestUpdateId is { } id ? latestUpdates[id].ToDto() : null));
    }

    /// <summary>The room's latest updates, newest first.</summary>
    private async Task<List<RoomUpdateDto>> GetHistoryAsync(Guid roomId, CancellationToken cancellationToken)
    {
        var updates = await db.RoomUpdates.AsNoTracking()
            .Include(u => u.Author).ThenInclude(a => a.Department)
            .Where(u => u.LocationId == roomId)
            .OrderByDescending(u => u.CreatedAt)
            .Take(HistoryLength)
            .ToListAsync(cancellationToken);

        return updates.ConvertAll(u => u.ToDto());
    }

    /// <summary>Tells the property about the room's new state, and returns it with its history.</summary>
    private async Task<RoomUpdateResult> PublishAsync(
        Location room, RequestSummaryDto? maintenanceRequest, CancellationToken cancellationToken)
    {
        var summary = (await GetRoomsAsync(l => l.Id == room.Id, cancellationToken)).Single();

        try
        {
            await hub.Clients.Group(HubGroups.Property(room.PropertyId)).RoomUpdated(new RoomUpdatedEvent(summary));
        }
        catch (Exception ex)
        {
            // The update is saved; boards that miss the event catch up when they reload.
            logger.LogWarning(ex, "Couldn't push the update to room {Room}.", room.Name);
        }

        var detail = new RoomDetailDto(summary, await GetHistoryAsync(room.Id, cancellationToken));
        return RoomUpdateResult.Success(new RoomUpdatePostedDto(detail, maintenanceRequest));
    }
}

public enum RoomUpdateFailureKind
{
    NotFound,
    Invalid,
}

/// <param name="Field">For <see cref="RoomUpdateFailureKind.Invalid"/>: the input field at fault.</param>
public sealed record RoomUpdateFailure(RoomUpdateFailureKind Kind, string Message, string? Field = null);

/// <summary>Either the room after the update, or why the update wasn't posted.</summary>
public sealed record RoomUpdateResult(RoomUpdatePostedDto? Posted, RoomUpdateFailure? Failure)
{
    public static RoomUpdateResult Success(RoomUpdatePostedDto posted) => new(posted, null);

    public static RoomUpdateResult NotFound() =>
        new(null, new RoomUpdateFailure(RoomUpdateFailureKind.NotFound, "That room doesn't exist."));

    public static RoomUpdateResult Invalid(string field, string message) =>
        new(null, new RoomUpdateFailure(RoomUpdateFailureKind.Invalid, message, field));
}
