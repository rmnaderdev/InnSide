using InnSide.Contracts.Properties;
using InnSide.Contracts.ShiftLog;
using InnSide.Web.Data;
using InnSide.Web.Features.Properties;
using Microsoft.EntityFrameworkCore;

namespace InnSide.Web.Features.ShiftLog;

internal static class ShiftNoteMapping
{
    /// <summary>Loads what <see cref="ToDto"/> reads: author, shift, audience and acknowledgments.</summary>
    public static IQueryable<ShiftNote> WithDtoData(this IQueryable<ShiftNote> notes) =>
        notes
            .Include(n => n.Author).ThenInclude(a => a.Department)
            .Include(n => n.Shift)
            .Include(n => n.Department)
            .Include(n => n.Acknowledgments).ThenInclude(a => a.User).ThenInclude(u => u.Department);

    public static ShiftNoteDto ToDto(this ShiftNote note, PropertyStaff staff) => new(
        note.Id,
        note.Text,
        note.Author.ToSummaryDto(),
        note.Department?.ToDto(),
        new ShiftDto(note.Shift.Name, note.Shift.StartTime, note.Shift.EndTime),
        note.ShiftDate,
        note.IsMustRead,
        note.CreatedAt,
        note.Acknowledgments
            .OrderBy(a => a.AcknowledgedAt)
            .Select(a => new ShiftNoteAcknowledgmentDto(a.User.ToSummaryDto(), a.AcknowledgedAt))
            .ToList(),
        staff.AudienceCount(note.DepartmentId, note.AuthorId));
}

/// <summary>Who works at the property, by department, to count a note's audience.</summary>
internal sealed class PropertyStaff(IReadOnlyList<(Guid UserId, Guid DepartmentId)> users)
{
    /// <summary>Reads the signed-in user's property (users are tenant-filtered).</summary>
    public static async Task<PropertyStaff> LoadAsync(InnSideDbContext db, CancellationToken cancellationToken)
    {
        var users = await db.Users
            .Select(u => new { u.Id, u.DepartmentId })
            .ToListAsync(cancellationToken);
        return new PropertyStaff(users.ConvertAll(u => (u.Id, u.DepartmentId)));
    }

    /// <summary>Everyone in the department (or at the property, for a note to everyone) except the author.</summary>
    public int AudienceCount(Guid? departmentId, Guid authorId) =>
        users.Count(u => u.UserId != authorId && (departmentId is null || u.DepartmentId == departmentId));
}
