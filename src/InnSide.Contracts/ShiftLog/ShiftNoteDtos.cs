using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using InnSide.Contracts.Properties;

namespace InnSide.Contracts.ShiftLog;

/// <summary>Field lengths shared by the validation attributes below and the database columns.</summary>
public static class ShiftNoteLimits
{
    public const int TextMaxLength = 1000;
}

/// <summary>
/// A note in the shift log. It's the same for every reader, so one event can update everyone:
/// each client works out from <see cref="Acknowledgments"/> whether it still has to acknowledge.
/// </summary>
/// <param name="Shift">The shift the note was written on.</param>
/// <param name="ShiftDate">The date that shift started, so a 2 AM note belongs to the night before.</param>
/// <param name="Audience">The department it's addressed to, or null for everyone.</param>
/// <param name="Acknowledgments">Who has acknowledged it, oldest first. Always empty unless it's must-read.</param>
/// <param name="AudienceSize">How many people it's addressed to, not counting the author: the "of 4" in "2 of 4 acknowledged".</param>
public sealed record ShiftNoteDto(
    Guid Id,
    ShiftDto Shift,
    DateOnly ShiftDate,
    DepartmentDto? Audience,
    string Text,
    bool IsMustRead,
    UserSummaryDto Author,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ShiftNoteAcknowledgmentDto> Acknowledgments,
    int AudienceSize)
{
    /// <summary>Whether the user still has to acknowledge it: it's must-read, addressed to them, and not theirs.</summary>
    public bool IsPendingFor(Guid userId, Guid departmentId) =>
        IsMustRead
        && Author.Id != userId
        && (Audience is null || Audience.Id == departmentId)
        && !Acknowledgments.Any(a => a.User.Id == userId);
}

public sealed record ShiftNoteAcknowledgmentDto(UserSummaryDto User, DateTimeOffset AcknowledgedAt);

/// <summary>What happened to a note, in a <see cref="ShiftNoteChangedEvent"/>.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ShiftNoteChange>))]
public enum ShiftNoteChange
{
    Created,
    Acknowledged,
}

/// <summary>Pushed to everyone at the property when a note is written or acknowledged.</summary>
/// <param name="ActorId">The author, or the user who acknowledged it.</param>
public sealed record ShiftNoteChangedEvent(ShiftNoteChange Change, Guid ActorId, ShiftNoteDto Note);

/// <summary>A new note. The server files it under the shift that's running.</summary>
public sealed class CreateShiftNoteDto
{
    /// <summary>The department it's for, or null for everyone.</summary>
    public Guid? AudienceDepartmentId { get; set; }

    [Required(ErrorMessage = "Write the note.")]
    [StringLength(ShiftNoteLimits.TextMaxLength, ErrorMessage = "Keep notes under 1,000 characters.")]
    public string Text { get; set; } = "";

    public bool IsMustRead { get; set; }
}
