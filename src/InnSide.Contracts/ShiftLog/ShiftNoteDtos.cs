using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using InnSide.Contracts.Properties;

namespace InnSide.Contracts.ShiftLog;

public static class ShiftNoteLimits
{
    public const int TextMaxLength = 2000;

    /// <summary>
    /// How far back an unacknowledged must-read note stays pinned for someone. Someone back from
    /// a few days off still sees what they missed; a note from last month doesn't nag forever.
    /// </summary>
    public const int MustReadWindowDays = 7;

    /// <summary>The longest range the log can be filtered to.</summary>
    public const int MaxDays = 31;
}

/// <summary>Someone who acknowledged a must-read note, and when.</summary>
public sealed record ShiftNoteAcknowledgmentDto(UserSummaryDto User, DateTimeOffset AcknowledgedAt);

/// <summary>A note in the shift log. The same for every viewer, so it can be pushed to the whole property.</summary>
/// <param name="Audience">The department it's addressed to, or null for everyone.</param>
/// <param name="Shift">The shift it was written on.</param>
/// <param name="ShiftDate">The date that shift started (a Night shift past midnight belongs to the day before).</param>
/// <param name="AudienceCount">For must-read notes: how many people should acknowledge it (its audience, minus the author).</param>
public sealed record ShiftNoteDto(
    Guid Id,
    string Text,
    UserSummaryDto Author,
    DepartmentDto? Audience,
    ShiftDto Shift,
    DateOnly ShiftDate,
    bool IsMustRead,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ShiftNoteAcknowledgmentDto> Acknowledgments,
    int AudienceCount)
{
    /// <summary>Whether <paramref name="userId"/> in <paramref name="departmentId"/> is someone this note is for.</summary>
    public bool IsFor(Guid userId, Guid departmentId) =>
        Author.Id != userId && (Audience is null || Audience.Id == departmentId);

    /// <summary>A must-read note this user still has to acknowledge.</summary>
    public bool NeedsAcknowledgmentFrom(Guid userId, Guid departmentId) =>
        IsMustRead && IsFor(userId, departmentId) && !Acknowledgments.Any(a => a.User.Id == userId);
}

[JsonConverter(typeof(JsonStringEnumConverter<ShiftNoteChange>))]
public enum ShiftNoteChange
{
    Created,
    Acknowledged,
}

/// <summary>Pushed to everyone at the property when a note is posted or acknowledged.</summary>
public sealed record ShiftNoteChangedEvent(ShiftNoteChange Change, Guid ActorId, ShiftNoteDto Note);

public sealed class CreateShiftNoteDto
{
    [Required(ErrorMessage = "Write the note.")]
    [StringLength(ShiftNoteLimits.TextMaxLength, ErrorMessage = "Keep notes under 2,000 characters.")]
    public string Text { get; set; } = "";

    /// <summary>The department it's for, or null for everyone.</summary>
    public Guid? DepartmentId { get; set; }

    public bool IsMustRead { get; set; }
}

/// <summary>
/// Filters for the shift log. With <see cref="Date"/>, the notes from that shift date; otherwise
/// the notes from the last <see cref="Days"/> days (1 by default).
/// </summary>
public sealed record ShiftNoteQuery(DateOnly? Date = null, int? Days = null, string? Shift = null, Guid? DepartmentId = null)
{
    /// <summary>The query string for these filters, starting with "?" (or empty).</summary>
    public string ToQueryString()
    {
        var parts = new List<string>();
        if (Date is { } date)
        {
            parts.Add($"date={date:yyyy-MM-dd}");
        }

        if (Days is { } days)
        {
            parts.Add($"days={days}");
        }

        if (!string.IsNullOrEmpty(Shift))
        {
            parts.Add($"shift={Uri.EscapeDataString(Shift)}");
        }

        if (DepartmentId is { } departmentId)
        {
            parts.Add($"departmentId={departmentId}");
        }

        return parts.Count == 0 ? "" : "?" + string.Join("&", parts);
    }
}
