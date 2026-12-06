using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using InnSide.Contracts.Properties;
using InnSide.Contracts.Requests;

namespace InnSide.Contracts.Rooms;

/// <summary>Field lengths shared by the validation attributes below and the database columns.</summary>
public static class RoomLimits
{
    /// <summary>The same as a request title, because "Also send to Maintenance" uses the note as the request's title.</summary>
    public const int NoteMaxLength = RequestLimits.TitleMaxLength;
}

/// <summary>A room as the board shows it: its current status and the latest update.</summary>
/// <param name="Id">The room's location id.</param>
/// <param name="Number">The room number, e.g. "305".</param>
/// <param name="Status">
/// Set by the latest update that has a status, since a note-only update leaves the status as it was.
/// <see cref="RoomStatus.NotStarted"/> until someone posts one.
/// </param>
/// <param name="LatestUpdate">The latest update of either kind, or null when the room has none yet.</param>
public sealed record RoomSummaryDto(Guid Id, string Number, int Floor, RoomStatus Status, RoomUpdateDto? LatestUpdate);

/// <summary>One update to a room: a status, a note, or both.</summary>
/// <param name="Status">Null for a note-only update, such as the front desk's "Early check-in at 11, please prioritize".</param>
public sealed record RoomUpdateDto(Guid Id, RoomStatus? Status, string? Note, UserSummaryDto Author, DateTimeOffset CreatedAt);

/// <summary>A room with its recent updates, newest first.</summary>
public sealed record RoomDetailDto(RoomSummaryDto Room, IReadOnlyList<RoomUpdateDto> History);

/// <summary>Pushed to everyone at the property when someone posts a room update, so every open board updates.</summary>
/// <param name="Room">The room after the update. Its <see cref="RoomSummaryDto.LatestUpdate"/> is the new update.</param>
public sealed record RoomUpdatedEvent(RoomSummaryDto Room);

/// <summary>A status, a note, or both.</summary>
public sealed class PostRoomUpdateDto
{
    [EnumDataType(typeof(RoomStatus), ErrorMessage = "Choose a status from the list.")]
    public RoomStatus? Status { get; set; }

    [StringLength(RoomLimits.NoteMaxLength, ErrorMessage = "Keep the note under 200 characters.")]
    public string? Note { get; set; }

    /// <summary>
    /// Only with <see cref="RoomStatus.NeedsMaintenance"/>: also sends Maintenance a Normal request
    /// for the room, titled <see cref="MaintenanceRequestTitle"/>.
    /// </summary>
    public bool SendToMaintenance { get; set; }

    /// <summary>The note without surrounding spaces, or null when there's no text.</summary>
    [JsonIgnore]
    public string? TrimmedNote => string.IsNullOrWhiteSpace(Note) ? null : Note.Trim();

    /// <summary>
    /// The title of the request <see cref="SendToMaintenance"/> creates: the note, or "Needs
    /// maintenance" without one. The room page previews it before posting.
    /// </summary>
    [JsonIgnore]
    public string MaintenanceRequestTitle => TrimmedNote ?? "Needs maintenance";
}

/// <summary>The room after the update, and the request it sent to Maintenance, if any.</summary>
public sealed record RoomUpdatePostedDto(RoomDetailDto Room, RequestSummaryDto? MaintenanceRequest);
