using System.Security.Claims;
using InnSide.Contracts.Properties;
using InnSide.Contracts.Realtime;
using InnSide.Contracts.Requests;
using InnSide.Contracts.Rooms;
using InnSide.Web.Data;
using InnSide.Web.Features.Auth;
using InnSide.Web.Features.Properties;
using InnSide.Web.Features.Requests;
using InnSide.Web.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace InnSide.Web.Features.Rooms;

/// <summary>
/// The room board and room updates. Anyone can post an update to any room. A Needs maintenance
/// update can also create a Maintenance request for the room, saved in the same transaction.
/// Room updates are for rooms only; areas don't appear on the board.
/// </summary>
public sealed class RoomService(
    InnSideDbContext db,
    RequestService requests,
    IHubContext<InnSideHub, IInnSideClient> hub,
    TimeProvider time,
    ILogger<RoomService> logger)
{
    /// <summary>Every room at the user's property in board order, each with its latest update and status.</summary>
    public async Task<List<RoomSummaryDto>> GetBoardAsync(CancellationToken cancellationToken)
    {
        var rooms = await db.Locations.AsNoTracking()
            .Where(l => l.Kind == LocationKind.Room)
            .OrderBy(l => l.SortOrder)
            .Select(l => new
            {
                Room = l,
                LatestId = db.RoomUpdates
                    .Where(u => u.LocationId == l.Id)
                    .OrderByDescending(u => u.CreatedAt)
                    .Select(u => (Guid?)u.Id)
                    .FirstOrDefault(),
                Status = db.RoomUpdates
                    .Where(u => u.LocationId == l.Id && u.Status != null)
                    .OrderByDescending(u => u.CreatedAt)
                    .Select(u => u.Status)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var latestIds = rooms.Where(r => r.LatestId is not null).Select(r => r.LatestId!.Value).ToList();
        var latest = await db.RoomUpdates.AsNoTracking()
            .WithDtoData()
            .Where(u => latestIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, cancellationToken);

        return rooms.ConvertAll(r => new RoomSummaryDto(
            r.Room.ToDto(),
            r.Status,
            r.LatestId is { } id ? latest[id].ToDto() : null));
    }

    /// <summary>A room by number with its recent history, or null if the property has no such room.</summary>
    public async Task<RoomDetailDto?> GetRoomAsync(string number, CancellationToken cancellationToken)
    {
        var room = await FindRoomAsync(number, cancellationToken);
        return room is null ? null : await GetDetailAsync(room, cancellationToken);
    }

    public async Task<RoomResult> PostUpdateAsync(
        ClaimsPrincipal user, string number, PostRoomUpdateDto input, CancellationToken cancellationToken)
    {
        var room = await FindRoomAsync(number, cancellationToken);
        if (room is null)
        {
            return RoomResult.NotFound();
        }

        var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
        if (input.Status is null && note is null)
        {
            return RoomResult.Invalid(nameof(PostRoomUpdateDto.Status), "Choose a status or write a note.");
        }

        if (input.SendToMaintenance && input.Status != RoomStatus.NeedsMaintenance)
        {
            return RoomResult.Invalid(
                nameof(PostRoomUpdateDto.SendToMaintenance), "Only a Needs maintenance update can be sent to Maintenance.");
        }

        Request? request = null;
        if (input.SendToMaintenance)
        {
            var maintenanceId = await db.Departments
                .Where(d => d.Kind == DepartmentKind.Maintenance)
                .OrderBy(d => d.SortOrder)
                .Select(d => (Guid?)d.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (maintenanceId is null)
            {
                return RoomResult.Invalid(nameof(PostRoomUpdateDto.SendToMaintenance), $"{room.Name}'s property has no Maintenance department.");
            }

            (request, var failure) = await requests.AddNewAsync(user, MaintenanceRequest(room, note, maintenanceId.Value), cancellationToken);
            if (request is null)
            {
                return RoomResult.Invalid(nameof(PostRoomUpdateDto.SendToMaintenance), failure!.Failure!.Message);
            }
        }

        var update = new RoomUpdate
        {
            OrganizationId = room.OrganizationId,
            PropertyId = room.PropertyId,
            LocationId = room.Id,
            Status = input.Status,
            Note = note,
            AuthorId = user.GetUserId(),
            CreatedAt = time.GetUtcNow(),
            Request = request,
        };
        db.RoomUpdates.Add(update);

        // One save for both, so there's never an update that says it sent a request that doesn't exist.
        if (request is null)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        else
        {
            await requests.SaveNewAsync(request, cancellationToken);
        }

        var posted = await db.RoomUpdates.AsNoTracking()
            .WithDtoData()
            .SingleAsync(u => u.Id == update.Id, cancellationToken);
        var postedDto = posted.ToDto();
        var detail = await GetDetailAsync(room, cancellationToken);

        try
        {
            await hub.Clients.Group(HubGroups.Property(room.PropertyId))
                .RoomUpdated(new RoomUpdatedEvent(user.GetUserId(), detail.Room, postedDto));
        }
        catch (Exception ex)
        {
            // The update is saved; boards that miss the event catch up when they reload.
            logger.LogWarning(ex, "Couldn't push the update for room {Room}.", room.Name);
        }

        if (request is not null)
        {
            await requests.PublishCreatedAsync(request, user, cancellationToken);
        }

        return RoomResult.Success(new RoomUpdatePostedDto(postedDto, detail));
    }

    /// <summary>The request a Needs maintenance update sends: the note is its title, as Room detail previews it.</summary>
    private static CreateRequestDto MaintenanceRequest(Location room, string? note, Guid maintenanceId) => new()
    {
        DepartmentId = maintenanceId,
        Title = note ?? $"Room {room.Name} needs maintenance",
        LocationId = room.Id,
        Priority = RequestPriority.Normal,
    };

    private Task<Location?> FindRoomAsync(string number, CancellationToken cancellationToken) =>
        db.Locations.AsNoTracking()
            .SingleOrDefaultAsync(l => l.Kind == LocationKind.Room && l.Name == number, cancellationToken);

    private async Task<RoomDetailDto> GetDetailAsync(Location room, CancellationToken cancellationToken)
    {
        var history = await db.RoomUpdates.AsNoTracking()
            .WithDtoData()
            .Where(u => u.LocationId == room.Id)
            .OrderByDescending(u => u.CreatedAt)
            .Take(RoomUpdateLimits.HistoryLength)
            .ToListAsync(cancellationToken);

        // The latest status is usually in the history; a long run of notes can push it further back.
        var status = history.FirstOrDefault(u => u.Status is not null)?.Status
            ?? await db.RoomUpdates
                .Where(u => u.LocationId == room.Id && u.Status != null)
                .OrderByDescending(u => u.CreatedAt)
                .Select(u => u.Status)
                .FirstOrDefaultAsync(cancellationToken);

        var historyDtos = history.ConvertAll(u => u.ToDto());
        return new RoomDetailDto(new RoomSummaryDto(room.ToDto(), status, historyDtos.FirstOrDefault()), historyDtos);
    }
}

public enum RoomFailureKind
{
    NotFound,
    Invalid,
}

/// <param name="Field">For <see cref="RoomFailureKind.Invalid"/>: the input field at fault.</param>
public sealed record RoomFailure(RoomFailureKind Kind, string Message, string? Field = null);

/// <summary>Either the posted update, or why it wasn't posted.</summary>
public sealed record RoomResult(RoomUpdatePostedDto? Posted, RoomFailure? Failure)
{
    public static RoomResult Success(RoomUpdatePostedDto posted) => new(posted, null);

    public static RoomResult NotFound() => new(null, new RoomFailure(RoomFailureKind.NotFound, "That room doesn't exist."));

    public static RoomResult Invalid(string field, string message) =>
        new(null, new RoomFailure(RoomFailureKind.Invalid, message, field));
}
