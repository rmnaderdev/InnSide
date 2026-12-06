using System.Linq.Expressions;
using InnSide.Contracts.Messaging;
using InnSide.Contracts.Properties;
using InnSide.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace InnSide.Web.Features.Messaging;

internal static class MessagingMapping
{
    public static readonly Expression<Func<Message, MessageDto>> ToDtoExpression = m => new MessageDto(
        m.Id,
        m.ConversationId,
        new UserSummaryDto(m.Sender.Id, m.Sender.DisplayName, new DepartmentDto(m.Sender.Department.Id, m.Sender.Department.Name, m.Sender.Department.Kind)),
        m.Text,
        m.CreatedAt);

    /// <summary>
    /// Each conversation as <paramref name="userId"/> sees it: the other person (for a direct
    /// message), the last message, and how many messages from others arrived after they last read it.
    /// </summary>
    public static IQueryable<ConversationRow> ToRows(this IQueryable<Conversation> conversations, Guid userId) =>
        conversations.AsNoTracking().Select(c => new ConversationRow(
            c.Id,
            c.Kind,
            c.CreatedAt,
            c.Department == null ? null : new DepartmentRow(c.Department.Id, c.Department.Name, c.Department.Kind, c.Department.SortOrder),
            c.Members
                .Where(m => m.UserId != userId)
                .Select(m => new PersonDto(
                    m.User.Id,
                    m.User.DisplayName,
                    new DepartmentDto(m.User.Department.Id, m.User.Department.Name, m.User.Department.Kind),
                    m.User.JobTitle))
                .FirstOrDefault(),
            c.Messages
                .OrderByDescending(m => m.CreatedAt)
                .Select(m => new MessageDto(
                    m.Id,
                    m.ConversationId,
                    new UserSummaryDto(m.Sender.Id, m.Sender.DisplayName, new DepartmentDto(m.Sender.Department.Id, m.Sender.Department.Name, m.Sender.Department.Kind)),
                    m.Text,
                    m.CreatedAt))
                .FirstOrDefault(),
            c.Messages.Count(m => m.SenderId != userId
                && !c.Members.Any(r => r.UserId == userId && r.LastReadAt != null && r.LastReadAt >= m.CreatedAt)),
            c.Members.Where(m => m.UserId == userId).Select(m => m.LastReadAt).FirstOrDefault()));
}

internal sealed record DepartmentRow(Guid Id, string Name, DepartmentKind Kind, int SortOrder);

/// <param name="Member">For a direct message: the other person. (For a channel, any other reader; ignored.)</param>
internal sealed record ConversationRow(
    Guid Id,
    ConversationKind Kind,
    DateTimeOffset CreatedAt,
    DepartmentRow? Department,
    PersonDto? Member,
    MessageDto? LastMessage,
    int UnreadCount,
    DateTimeOffset? LastReadAt)
{
    public ConversationDto ToDto()
    {
        var department = Department is { } d ? new DepartmentDto(d.Id, d.Name, d.Kind) : null;
        var otherPerson = Kind == ConversationKind.Direct ? Member : null;
        var name = Kind switch
        {
            ConversationKind.AllStaff => "All staff",
            ConversationKind.Department => department?.Name ?? "Department",
            _ => otherPerson?.DisplayName ?? "Direct message",
        };

        return new ConversationDto(Id, Kind, name, department, otherPerson, LastMessage, UnreadCount, LastReadAt);
    }
}

/// <summary>Creates a property's channels: all staff, and one per department.</summary>
internal static class ChannelSetup
{
    /// <summary>
    /// Adds whichever channels are missing (a new property, or a new department). Needs the
    /// tenant filter scoped to <paramref name="property"/>.
    /// </summary>
    public static async Task EnsureChannelsAsync(InnSideDbContext db, Property property, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var existing = await db.Conversations
            .Where(c => c.Kind != ConversationKind.Direct)
            .Select(c => c.Key)
            .ToHashSetAsync(cancellationToken);
        var departments = await db.Departments.Select(d => d.Id).ToListAsync(cancellationToken);

        var missing = new List<Conversation>();
        if (!existing.Contains(ConversationKeys.AllStaff))
        {
            missing.Add(New(ConversationKind.AllStaff, ConversationKeys.AllStaff, departmentId: null));
        }

        foreach (var departmentId in departments)
        {
            var key = ConversationKeys.Department(departmentId);
            if (!existing.Contains(key))
            {
                missing.Add(New(ConversationKind.Department, key, departmentId));
            }
        }

        if (missing.Count == 0)
        {
            return;
        }

        db.Conversations.AddRange(missing);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation })
        {
            // Another request created them at the same moment.
        }
        finally
        {
            foreach (var conversation in missing)
            {
                db.Entry(conversation).State = EntityState.Detached;
            }
        }

        Conversation New(ConversationKind kind, string key, Guid? departmentId) => new()
        {
            OrganizationId = property.OrganizationId,
            PropertyId = property.Id,
            Kind = kind,
            Key = key,
            DepartmentId = departmentId,
            CreatedAt = now,
        };
    }
}
