using System.ComponentModel.DataAnnotations;
using InnSide.Contracts.Properties;

namespace InnSide.Contracts.Rooms;

/// <summary>Field lengths shared by the validation attributes below and the database columns.</summary>
public static class RoomUpdateLimits
{
    /// <summary>
    /// The same as a request title, because a note sent to Maintenance becomes the request's title.
    /// </summary>
    public const int NoteMaxLength = 200;

    /// <summary>How many updates Room detail shows, newest first.</summary>
    public const int HistoryLength = 20;
}

/// <summary>One room update: a status, a note, or both.</summary>
/// <param name="Status">Null for a note-only update, which keeps the room's previous status.</param>
/// <param name="RequestNumber">The Maintenance request posted with it, if any.</param>
public sealed record RoomUpdateDto(
    Guid Id,
    Guid RoomId,
    RoomStatus? Status,
    string? Note,
    UserSummaryDto Author,
    DateTimeOffset CreatedAt,
    int? RequestNumber);

/// <summary>A tile on the room board.</summary>
/// <param name="Status">The latest status anyone posted, or null if nobody has (shown as Not started).</param>
/// <param name="Latest">The latest update of any kind, which may be a note-only one.</param>
public sealed record RoomSummaryDto(LocationDto Room, RoomStatus? Status, RoomUpdateDto? Latest);

/// <summary>A room with its recent updates, newest first.</summary>
public sealed record RoomDetailDto(RoomSummaryDto Room, IReadOnlyList<RoomUpdateDto> History);

/// <summary>What posting an update returns: the update itself and the room as it is now.</summary>
public sealed record RoomUpdatePostedDto(RoomUpdateDto Update, RoomDetailDto Room);

/// <summary>Pushed to everyone at the property when someone posts a room update.</summary>
/// <param name="ActorId">Who posted it.</param>
public sealed record RoomUpdatedEvent(Guid ActorId, RoomSummaryDto Room, RoomUpdateDto Update);

public sealed class PostRoomUpdateDto
{
    /// <summary>Null for a note-only update. An update needs a status, a note, or both.</summary>
    [EnumDataType(typeof(RoomStatus), ErrorMessage = "Choose one of the statuses.")]
    public RoomStatus? Status { get; set; }

    [StringLength(RoomUpdateLimits.NoteMaxLength, ErrorMessage = "Keep the note under 200 characters.")]
    public string? Note { get; set; }

    /// <summary>With <see cref="RoomStatus.NeedsMaintenance"/>: also create a Maintenance request for the room.</summary>
    public bool SendToMaintenance { get; set; }
}
