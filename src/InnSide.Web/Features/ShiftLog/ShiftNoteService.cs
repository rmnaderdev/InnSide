using System.Security.Claims;
using InnSide.Contracts.Properties;
using InnSide.Contracts.Realtime;
using InnSide.Contracts.ShiftLog;
using InnSide.Web.Data;
using InnSide.Web.Features.Auth;
using InnSide.Web.Features.Properties;
using InnSide.Web.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InnSide.Web.Features.ShiftLog;

/// <summary>Which notes the log shows. Every filter is optional; together they narrow the list.</summary>
/// <param name="Since">Only notes written at or after this time ("Last 24 hours").</param>
/// <param name="Date">Only notes from shifts that started on this date.</param>
/// <param name="Shift">Only notes from the shift with this name.</param>
/// <param name="DepartmentId">Only notes to this department, and notes to everyone.</param>
public sealed record ShiftLogFilter(DateTimeOffset? Since, DateOnly? Date, string? Shift, Guid? DepartmentId);

/// <summary>
/// The shift log. Anyone can write a note to any department or to everyone. Must-read notes stay
/// pinned for each person they're addressed to (except the author) until that person acknowledges them.
/// </summary>
public sealed class ShiftNoteService(
    InnSideDbContext db,
    IHubContext<InnSideHub, IInnSideClient> hub,
    TimeProvider time,
    ILogger<ShiftNoteService> logger)
{
    /// <summary>The most notes one page of the log shows. The filters keep it well under this.</summary>
    private const int MaxNotes = 200;

    private static readonly ServiceFailure NoteNotFound = ServiceFailure.NotFound("That note doesn't exist.");

    /// <summary>The log, newest first.</summary>
    public Task<List<ShiftNoteDto>> GetLogAsync(ShiftLogFilter filter, CancellationToken cancellationToken)
    {
        var notes = db.ShiftNotes.AsQueryable();

        if (filter.Since is { } since)
        {
            notes = notes.Where(n => n.CreatedAt >= since);
        }

        if (filter.Date is { } date)
        {
            notes = notes.Where(n => n.ShiftDate == date);
        }

        if (!string.IsNullOrWhiteSpace(filter.Shift))
        {
            notes = notes.Where(n => n.ShiftDefinition.Name == filter.Shift);
        }

        if (filter.DepartmentId is { } departmentId)
        {
            notes = notes.Where(n => n.AudienceDepartmentId == null || n.AudienceDepartmentId == departmentId);
        }

        return ToDtosAsync(notes.OrderByDescending(n => n.CreatedAt).Take(MaxNotes), cancellationToken);
    }

    /// <summary>
    /// Must-read notes the user still has to acknowledge, newest first: addressed to everyone or to
    /// their department, not written by them, however old. They don't expire.
    /// </summary>
    public Task<List<ShiftNoteDto>> GetMustReadAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        var departmentId = user.GetDepartmentId();

        var notes = db.ShiftNotes
            .Where(n => n.IsMustRead
                && n.AuthorId != userId
                && (n.AudienceDepartmentId == null || n.AudienceDepartmentId == departmentId)
                && !n.Acknowledgments.Any(a => a.UserId == userId))
            .OrderByDescending(n => n.CreatedAt);

        return ToDtosAsync(notes, cancellationToken);
    }

    /// <summary>One note, as everyone sees it, or null if there's no such note at the user's property.</summary>
    public async Task<ShiftNoteDto?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        (await ToDtosAsync(db.ShiftNotes.Where(n => n.Id == id), cancellationToken)).SingleOrDefault();

    /// <summary>
    /// Writes a note, filed under the shift running now at the property. A note written at 2 AM
    /// goes under the Night shift of the day before.
    /// </summary>
    public async Task<ServiceResult<ShiftNoteDto>> CreateAsync(
        ClaimsPrincipal user, CreateShiftNoteDto input, CancellationToken cancellationToken)
    {
        // The validation attributes have already checked the text is there and not too long.
        var text = input.Text.Trim();

        if (input.AudienceDepartmentId is { } departmentId
            && !await db.Departments.AnyAsync(d => d.Id == departmentId, cancellationToken))
        {
            return ServiceFailure.Invalid(nameof(CreateShiftNoteDto.AudienceDepartmentId), "Choose who it's for from the list.");
        }

        var propertyId = user.GetPropertyId();
        var property = await db.Properties
            .Where(p => p.Id == propertyId)
            .Select(p => new { p.OrganizationId, p.TimeZoneId })
            .SingleAsync(cancellationToken);
        var shifts = await db.ShiftDefinitions
            .Select(s => new { s.Id, Shift = new ShiftDto(s.Name, s.StartTime, s.EndTime) })
            .ToListAsync(cancellationToken);

        var now = time.GetUtcNow();
        if (PropertyTime.CurrentShift(now, property.TimeZoneId, shifts.Select(s => s.Shift)) is not { } current)
        {
            return ServiceFailure.Conflict("No shift is running right now, so there's no shift to file the note under.");
        }

        var note = new ShiftNote
        {
            OrganizationId = property.OrganizationId,
            PropertyId = propertyId,
            ShiftDefinitionId = shifts.Single(s => s.Shift == current.Shift).Id,
            ShiftDate = current.ShiftDate,
            AudienceDepartmentId = input.AudienceDepartmentId,
            Text = text,
            IsMustRead = input.IsMustRead,
            AuthorId = user.GetUserId(),
            CreatedAt = now,
        };
        db.ShiftNotes.Add(note);
        await db.SaveChangesAsync(cancellationToken);

        return await PublishAsync(note.Id, ShiftNoteChange.Created, user, cancellationToken);
    }

    /// <summary>
    /// Acknowledges a must-read note for the user. Only the people it's addressed to can, not its
    /// author. Acknowledging it again returns it as it is.
    /// </summary>
    public async Task<ServiceResult<ShiftNoteDto>> AcknowledgeAsync(ClaimsPrincipal user, Guid id, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        var note = await db.ShiftNotes
            .Where(n => n.Id == id)
            .Select(n => new
            {
                n.OrganizationId,
                n.PropertyId,
                n.IsMustRead,
                n.AuthorId,
                n.AudienceDepartmentId,
                Acknowledged = n.Acknowledgments.Any(a => a.UserId == userId),
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (note is null)
        {
            return NoteNotFound;
        }

        if (!note.IsMustRead)
        {
            return ServiceFailure.Conflict("Only must-read notes need acknowledging.");
        }

        if (note.AuthorId == userId)
        {
            return ServiceFailure.Forbidden("You wrote this note, so there's nothing to acknowledge.");
        }

        if (note.AudienceDepartmentId is { } departmentId && departmentId != user.GetDepartmentId())
        {
            return ServiceFailure.Forbidden("This note is for another department.");
        }

        if (note.Acknowledged)
        {
            return (await GetAsync(id, cancellationToken))!;
        }

        db.ShiftNoteAcknowledgments.Add(new ShiftNoteAcknowledgment
        {
            ShiftNoteId = id,
            UserId = userId,
            OrganizationId = note.OrganizationId,
            PropertyId = note.PropertyId,
            AcknowledgedAt = time.GetUtcNow(),
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsAlreadyAcknowledged(ex))
        {
            // A second tap got there first. It's acknowledged either way, and that tap sent the event.
            db.ChangeTracker.Clear();
            return (await GetAsync(id, cancellationToken))!;
        }

        return await PublishAsync(id, ShiftNoteChange.Acknowledged, user, cancellationToken);
    }

    private static bool IsAlreadyAcknowledged(DbUpdateException ex) =>
        ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ShiftNoteAcknowledgmentConfiguration.KeyName,
        };

    /// <summary>Reloads the saved note, tells the property about it, and returns it.</summary>
    private async Task<ServiceResult<ShiftNoteDto>> PublishAsync(
        Guid id, ShiftNoteChange change, ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var note = (await GetAsync(id, cancellationToken))!;

        try
        {
            await hub.Clients.Group(HubGroups.Property(user.GetPropertyId()))
                .ShiftNoteChanged(new ShiftNoteChangedEvent(change, user.GetUserId(), note));
        }
        catch (Exception ex)
        {
            // The note is saved; clients that miss the event catch up when they reload.
            logger.LogWarning(ex, "Couldn't push {Change} for shift note {Id}.", change, id);
        }

        return note;
    }

    /// <summary>
    /// Projects notes to DTOs in one query. The audience size counts the property's staff in the
    /// note's department (or all of them, for everyone), not counting the author.
    /// </summary>
    private Task<List<ShiftNoteDto>> ToDtosAsync(IQueryable<ShiftNote> notes, CancellationToken cancellationToken) =>
        notes
            .Select(n => new ShiftNoteDto(
                n.Id,
                new ShiftDto(n.ShiftDefinition.Name, n.ShiftDefinition.StartTime, n.ShiftDefinition.EndTime),
                n.ShiftDate,
                n.AudienceDepartment == null
                    ? null
                    : new DepartmentDto(n.AudienceDepartment.Id, n.AudienceDepartment.Name, n.AudienceDepartment.Kind),
                n.Text,
                n.IsMustRead,
                new UserSummaryDto(
                    n.Author.Id,
                    n.Author.DisplayName,
                    new DepartmentDto(n.Author.Department.Id, n.Author.Department.Name, n.Author.Department.Kind)),
                n.CreatedAt,
                n.Acknowledgments
                    .OrderBy(a => a.AcknowledgedAt)
                    .Select(a => new ShiftNoteAcknowledgmentDto(
                        new UserSummaryDto(
                            a.User.Id,
                            a.User.DisplayName,
                            new DepartmentDto(a.User.Department.Id, a.User.Department.Name, a.User.Department.Kind)),
                        a.AcknowledgedAt))
                    .ToList(),
                db.Users.Count(u =>
                    u.Id != n.AuthorId && (n.AudienceDepartmentId == null || u.DepartmentId == n.AudienceDepartmentId))))
            .ToListAsync(cancellationToken);
}
