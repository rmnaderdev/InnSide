using System.Security.Claims;
using InnSide.Contracts.Messaging;
using InnSide.Contracts.Properties;
using InnSide.Web.Data;
using InnSide.Web.Features.Auth;
using Microsoft.EntityFrameworkCore;

namespace InnSide.Web.Features.Messaging;

/// <summary>
/// Conversations and their messages. Everyone at the property can see every channel. A direct
/// message is visible only to its two people: for anyone else it doesn't exist, so they get a 404.
/// </summary>
public sealed class ConversationService(InnSideDbContext db)
{
    /// <summary>How many messages a page of a conversation holds.</summary>
    public const int PageSize = 30;

    /// <summary>
    /// The user's conversations: All staff, their own department's channel, the other channels in
    /// the usual department order, then their direct messages, latest first. A direct message with
    /// no messages yet is left out.
    /// </summary>
    public Task<List<ConversationSummaryDto>> GetConversationsAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        var departmentId = user.GetDepartmentId();

        var conversations = VisibleTo(userId)
            .Where(c => c.Kind != ConversationKind.Direct || c.Messages.Any())
            .OrderBy(c => c.Kind == ConversationKind.AllStaff ? 0 : c.Kind == ConversationKind.Department ? 1 : 2)
            .ThenBy(c => c.DepartmentId == departmentId ? 0 : 1)
            .ThenBy(c => c.Department!.SortOrder)
            .ThenByDescending(c => c.Messages.Max(m => (DateTimeOffset?)m.CreatedAt));

        return ToSummariesAsync(conversations, userId, cancellationToken);
    }

    /// <summary>One conversation, or null if there's no such conversation that the user can see.</summary>
    public async Task<ConversationSummaryDto?> GetConversationAsync(ClaimsPrincipal user, Guid id, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        var conversations = await ToSummariesAsync(VisibleTo(userId).Where(c => c.Id == id), userId, cancellationToken);
        return conversations.SingleOrDefault();
    }

    /// <summary>
    /// A page of the conversation's messages, oldest first: the latest ones, or with
    /// <paramref name="before"/>, the ones sent before then. Null if there's no such conversation
    /// that the user can see.
    /// </summary>
    public async Task<MessagePageDto?> GetMessagesAsync(
        ClaimsPrincipal user, Guid id, DateTimeOffset? before, CancellationToken cancellationToken)
    {
        // Npgsql only compares timestamps in UTC.
        var beforeUtc = before?.ToUniversalTime();

        // Newest first, and one more than a page, to tell whether there's an earlier page.
        var newestFirst = await VisibleTo(user.GetUserId())
            .Where(c => c.Id == id)
            .Select(c => c.Messages
                .Where(m => beforeUtc == null || m.CreatedAt < beforeUtc)
                .OrderByDescending(m => m.CreatedAt)
                .Take(PageSize + 1)
                .Select(m => new MessageDto(
                    m.Id,
                    m.ConversationId,
                    new UserSummaryDto(
                        m.Sender.Id,
                        m.Sender.DisplayName,
                        new DepartmentDto(m.Sender.Department.Id, m.Sender.Department.Name, m.Sender.Department.Kind)),
                    m.Text,
                    m.CreatedAt))
                .ToList())
            .SingleOrDefaultAsync(cancellationToken);

        if (newestFirst is null)
        {
            return null;
        }

        var page = newestFirst.Take(PageSize).Reverse().ToList();
        return new MessagePageDto(page, HasMore: newestFirst.Count > PageSize);
    }

    /// <summary>The conversations the user can see: every channel, and the direct messages they're in.</summary>
    private IQueryable<Conversation> VisibleTo(Guid userId) =>
        db.Conversations.Where(c => c.Kind != ConversationKind.Direct || c.Members.Any(m => m.UserId == userId));

    /// <summary>
    /// Projects conversations to how the user sees them, in one query. Unread messages are other
    /// people's messages after the user's read position, or all of them if the user has none.
    /// </summary>
    private static Task<List<ConversationSummaryDto>> ToSummariesAsync(
        IQueryable<Conversation> conversations, Guid userId, CancellationToken cancellationToken) =>
        conversations
            .Select(c => new
            {
                Conversation = c,
                LastReadAt = c.Members.Where(m => m.UserId == userId).Select(m => m.LastReadAt).FirstOrDefault(),
            })
            .Select(x => new ConversationSummaryDto(
                x.Conversation.Id,
                x.Conversation.Kind,
                x.Conversation.Department == null
                    ? null
                    : new DepartmentDto(x.Conversation.Department.Id, x.Conversation.Department.Name, x.Conversation.Department.Kind),
                x.Conversation.Members
                    .Where(m => x.Conversation.Kind == ConversationKind.Direct && m.UserId != userId)
                    .Select(m => new UserSummaryDto(
                        m.User.Id,
                        m.User.DisplayName,
                        new DepartmentDto(m.User.Department.Id, m.User.Department.Name, m.User.Department.Kind)))
                    .FirstOrDefault(),
                x.Conversation.Messages
                    .OrderByDescending(m => m.CreatedAt)
                    .Select(m => new MessageDto(
                        m.Id,
                        m.ConversationId,
                        new UserSummaryDto(
                            m.Sender.Id,
                            m.Sender.DisplayName,
                            new DepartmentDto(m.Sender.Department.Id, m.Sender.Department.Name, m.Sender.Department.Kind)),
                        m.Text,
                        m.CreatedAt))
                    .FirstOrDefault(),
                x.Conversation.Messages.Count(m => m.SenderId != userId && (x.LastReadAt == null || m.CreatedAt > x.LastReadAt)),
                x.LastReadAt))
            .ToListAsync(cancellationToken);
}
