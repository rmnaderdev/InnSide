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

/// <summary>
/// The shift log. Anyone can post a note to their property's log, addressed to a department or to
/// everyone; the server files it under the shift running when it's posted. A must-read note asks
/// its audience (the department, or everyone, minus the author) to acknowledge it.
/// </summary>
public sealed class ShiftLogService(
    InnSideDbContext db,
    IHubContext<InnSideHub, IInnSideClient> hub,
    TimeProvider time,
    ILogger<ShiftLogService> logger)
{
    /// <summary>The most notes one page of the log shows.</summary>
    private const int MaxNotes = 200;

    /// <summary>The log, newest first, filtered by <paramref name="query"/>.</summary>
    public async Task<List<ShiftNoteDto>> GetLogAsync(ShiftNoteQuery query, CancellationToken cancellationToken)
    {
        var notes = db.ShiftNotes.AsNoTracking().WithDtoData();

        if (query.Date is { } date)
        {
            notes = notes.Where(n => n.ShiftDate == date);
        }
        else
        {
            var since = time.GetUtcNow().AddDays(-Math.Clamp(query.Days ?? 1, 1, ShiftNoteLimits.MaxDays));
            notes = notes.Where(n => n.CreatedAt >= since);
        }

        if (!string.IsNullOrWhiteSpace(query.Shift))
        {
            notes = notes.Where(n => n.Shift.Name == query.Shift);
        }

        // A note to everyone is for every department too.
        if (query.DepartmentId is { } departmentId)
        {
            notes = notes.Where(n => n.DepartmentId == null || n.DepartmentId == departmentId);
        }

        var list = await notes.OrderByDescending(n => n.CreatedAt).Take(MaxNotes).ToListAsync(cancellationToken);
        return await ToDtosAsync(list, cancellationToken);
    }

    /// <summary>Recent must-read notes for the user that they haven't acknowledged yet, newest first.</summary>
    public async Task<List<ShiftNoteDto>> GetMustReadAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        var departmentId = user.GetDepartmentId();
        var since = time.GetUtcNow().AddDays(-ShiftNoteLimits.MustReadWindowDays);

        var list = await db.ShiftNotes.AsNoTracking()
            .WithDtoData()
            .Where(n => n.IsMustRead
                && n.CreatedAt >= since
                && n.AuthorId != userId
                && (n.DepartmentId == null || n.DepartmentId == departmentId)
                && !n.Acknowledgments.Any(a => a.UserId == userId))
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync(cancellationToken);

        return await ToDtosAsync(list, cancellationToken);
    }

    public async Task<ServiceResult<ShiftNoteDto>> CreateAsync(
        ClaimsPrincipal user, CreateShiftNoteDto input, CancellationToken cancellationToken)
    {
        Department? department = null;
        if (input.DepartmentId is { } departmentId)
        {
            department = await db.Departments.SingleOrDefaultAsync(d => d.Id == departmentId, cancellationToken);
            if (department is null)
            {
                return ServiceFailure.Invalid(nameof(CreateShiftNoteDto.DepartmentId), "Choose who it's for.");
            }
        }

        var propertyId = user.GetPropertyId();
        var property = await db.Properties.SingleAsync(p => p.Id == propertyId, cancellationToken);
        var shifts = await db.ShiftDefinitions.ToListAsync(cancellationToken);
        var now = time.GetUtcNow();

        var current = PropertyTime.ShiftAt(now, property.TimeZoneId, shifts.Select(s => new ShiftDto(s.Name, s.StartTime, s.EndTime)));
        if (current is not { } shift)
        {
            return ServiceFailure.Conflict($"No shift is running at {property.Name} right now, so there's no log to post to.");
        }

        var note = new ShiftNote
        {
            OrganizationId = property.OrganizationId,
            PropertyId = property.Id,
            AuthorId = user.GetUserId(),
            ShiftDefinitionId = shifts.Single(s => s.Name == shift.Shift.Name).Id,
            ShiftDate = shift.ShiftDate,
            DepartmentId = department?.Id,
            Text = input.Text.Trim(),
            IsMustRead = input.IsMustRead,
            CreatedAt = now,
        };
        db.ShiftNotes.Add(note);
        await db.SaveChangesAsync(cancellationToken);

        return await PublishAsync(note.Id, ShiftNoteChange.Created, user, cancellationToken);
    }

    /// <summary>Acknowledges a must-read note. Acknowledging twice is fine; the first time counts.</summary>
    public async Task<ServiceResult<ShiftNoteDto>> AcknowledgeAsync(ClaimsPrincipal user, Guid noteId, CancellationToken cancellationToken)
    {
        var note = await db.ShiftNotes
            .Include(n => n.Department)
            .Include(n => n.Acknowledgments)
            .SingleOrDefaultAsync(n => n.Id == noteId, cancellationToken);
        if (note is null)
        {
            return ServiceFailure.NotFound("That note doesn't exist.");
        }

        if (!note.IsMustRead)
        {
            return ServiceFailure.Conflict("Only must-read notes need acknowledging.");
        }

        var userId = user.GetUserId();
        if (note.AuthorId == userId)
        {
            return ServiceFailure.Forbidden("You wrote this note, so there's nothing to acknowledge.");
        }

        if (note.Department is { } audience && audience.Id != user.GetDepartmentId())
        {
            return ServiceFailure.Forbidden($"This note is for {audience.Name}.");
        }

        if (note.Acknowledgments.Any(a => a.UserId == userId))
        {
            return await LoadDtoAsync(note.Id, cancellationToken);
        }

        note.Acknowledgments.Add(new ShiftNoteAcknowledgment
        {
            OrganizationId = note.OrganizationId,
            PropertyId = note.PropertyId,
            UserId = userId,
            AcknowledgedAt = time.GetUtcNow(),
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // A double tap: the other request saved it first.
            return await LoadDtoAsync(note.Id, cancellationToken);
        }

        return await PublishAsync(note.Id, ShiftNoteChange.Acknowledged, user, cancellationToken);
    }

    private async Task<List<ShiftNoteDto>> ToDtosAsync(List<ShiftNote> notes, CancellationToken cancellationToken)
    {
        var staff = await PropertyStaff.LoadAsync(db, cancellationToken);
        return notes.ConvertAll(n => n.ToDto(staff));
    }

    private async Task<ShiftNoteDto> LoadDtoAsync(Guid noteId, CancellationToken cancellationToken)
    {
        var note = await db.ShiftNotes.AsNoTracking().WithDtoData().SingleAsync(n => n.Id == noteId, cancellationToken);
        return note.ToDto(await PropertyStaff.LoadAsync(db, cancellationToken));
    }

    /// <summary>Reloads the saved note, tells the property about it, and returns it.</summary>
    private async Task<ShiftNoteDto> PublishAsync(Guid noteId, ShiftNoteChange change, ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var note = await LoadDtoAsync(noteId, cancellationToken);

        try
        {
            await hub.Clients.Group(HubGroups.Property(user.GetPropertyId()))
                .ShiftNoteChanged(new ShiftNoteChangedEvent(change, user.GetUserId(), note));
        }
        catch (Exception ex)
        {
            // The change is saved; clients that miss the event catch up when they reload.
            logger.LogWarning(ex, "Couldn't push {Change} for shift note {NoteId}.", change, noteId);
        }

        return note;
    }
}
