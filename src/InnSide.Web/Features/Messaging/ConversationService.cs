using System.Security.Claims;
using InnSide.Contracts.Messaging;
using InnSide.Contracts.Properties;
using InnSide.Contracts.Realtime;
using InnSide.Web.Data;
using InnSide.Web.Features.Auth;
using InnSide.Web.Features.Properties;
using InnSide.Web.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InnSide.Web.Features.Messaging;

/// <summary>
/// Conversations and their messages. Everyone at the property can see, and post in, every channel.
/// A direct message is visible only to its two people: for anyone else it doesn't exist, so they
/// get a 404. New and deleted messages are pushed live: a channel's to the whole property, a direct
/// message's only to its two people.
/// </summary>
public sealed class ConversationService(
    InnSideDbContext db,
    IHubContext<InnSideHub, IInnSideClient> hub,
    TimeProvider time,
    ILogger<ConversationService> logger)
{
    /// <summary>How many messages a page of a conversation holds.</summary>
    public const int PageSize = 30;

    private static readonly ServiceFailure ConversationNotFound = ServiceFailure.NotFound("That conversation doesn't exist.");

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
                    m.DeletedAt == null ? m.Text : "",
                    m.CreatedAt,
                    m.DeletedAt != null))
                .ToList())
            .SingleOrDefaultAsync(cancellationToken);

        if (newestFirst is null)
        {
            return null;
        }

        var page = newestFirst.Take(PageSize).Reverse().ToList();
        return new MessagePageDto(page, HasMore: newestFirst.Count > PageSize);
    }

    /// <summary>
    /// Sends a message, and tells whoever can see the conversation. Sending also marks the
    /// conversation read for the sender, up to their own message. The read position is saved first:
    /// if that fails, nothing was sent and the user can simply try again, without a duplicate.
    /// </summary>
    public async Task<ServiceResult<MessageDto>> SendAsync(
        ClaimsPrincipal user, Guid id, SendMessageDto input, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        var conversation = await VisibleTo(userId)
            .Where(c => c.Id == id)
            .Select(c => new { c.OrganizationId, c.PropertyId, c.Kind, MemberIds = c.Members.Select(m => m.UserId).ToList() })
            .SingleOrDefaultAsync(cancellationToken);
        if (conversation is null)
        {
            return ConversationNotFound;
        }

        var sentAt = Now();
        await MoveReadPositionAsync(id, userId, conversation.OrganizationId, conversation.PropertyId, sentAt, cancellationToken);

        // The validation attributes have already checked the text is there and not too long.
        var message = new Message
        {
            OrganizationId = conversation.OrganizationId,
            PropertyId = conversation.PropertyId,
            ConversationId = id,
            SenderId = userId,
            Text = input.Text.Trim(),
            CreatedAt = sentAt,
        };
        db.Messages.Add(message);
        await db.SaveChangesAsync(cancellationToken);

        var sender = await db.Users.AsNoTracking()
            .Include(u => u.Department)
            .SingleAsync(u => u.Id == userId, cancellationToken);
        var sent = new MessageDto(message.Id, id, sender.ToSummaryDto(), message.Text, message.CreatedAt);

        await PublishAsync(
            conversation.Kind, conversation.PropertyId, conversation.MemberIds, sent.Id,
            clients => clients.MessageCreated(new MessageCreatedEvent(sent)));
        return sent;
    }

    /// <summary>
    /// Deletes a message the user sent, and tells whoever can see the conversation. The row stays in
    /// the database with its text, but the text is never returned again. Deleting it twice changes
    /// nothing. Returns why it couldn't, or null.
    /// </summary>
    public async Task<ServiceFailure?> DeleteMessageAsync(
        ClaimsPrincipal user, Guid id, Guid messageId, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        var conversation = await VisibleTo(userId)
            .Where(c => c.Id == id)
            .Select(c => new
            {
                c.PropertyId,
                c.Kind,
                MemberIds = c.Members.Select(m => m.UserId).ToList(),
                Message = c.Messages.SingleOrDefault(m => m.Id == messageId),
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (conversation is null)
        {
            return ConversationNotFound;
        }

        if (conversation.Message is not { } message)
        {
            return ServiceFailure.NotFound("That message doesn't exist.");
        }

        if (message.SenderId != userId)
        {
            return ServiceFailure.Forbidden("You can only delete your own messages.");
        }

        if (message.DeletedAt is not null)
        {
            return null;
        }

        message.DeletedAt = Now();
        await db.SaveChangesAsync(cancellationToken);

        await PublishAsync(
            conversation.Kind, conversation.PropertyId, conversation.MemberIds, messageId,
            clients => clients.MessageDeleted(new MessageDeletedEvent(id, messageId)));
        return null;
    }

    /// <summary>Marks everything in the conversation read for the user, so its unread count drops to zero.</summary>
    public async Task<ServiceResult<ConversationSummaryDto>> MarkReadAsync(ClaimsPrincipal user, Guid id, CancellationToken cancellationToken)
    {
        var conversation = await VisibleTo(user.GetUserId())
            .Where(c => c.Id == id)
            .Select(c => new { c.OrganizationId, c.PropertyId })
            .SingleOrDefaultAsync(cancellationToken);
        if (conversation is null)
        {
            return ConversationNotFound;
        }

        await MoveReadPositionAsync(
            id, user.GetUserId(), conversation.OrganizationId, conversation.PropertyId, Now(), cancellationToken);

        return (await GetConversationAsync(user, id, cancellationToken))!;
    }

    /// <summary>
    /// Tells whoever can see the conversation that the user is typing in it. Nothing is saved.
    /// Returns why it couldn't, or null.
    /// </summary>
    public async Task<ServiceFailure?> NotifyTypingAsync(ClaimsPrincipal user, Guid id, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        var conversation = await VisibleTo(userId)
            .Where(c => c.Id == id)
            .Select(c => new
            {
                c.PropertyId,
                c.Kind,
                MemberIds = c.Members.Select(m => m.UserId).ToList(),
                TypistName = db.Users.Where(u => u.Id == userId).Select(u => u.DisplayName).Single(),
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (conversation is null)
        {
            return ConversationNotFound;
        }

        await RecipientsOf(conversation.Kind, conversation.PropertyId, conversation.MemberIds)
            .UserTyping(new UserTypingEvent(id, userId, conversation.TypistName));
        return null;
    }

    /// <summary>
    /// Opens the user's direct message with someone else at the property, starting it if there
    /// isn't one. It stays out of both people's lists until it has a message.
    /// </summary>
    public async Task<ServiceResult<ConversationSummaryDto>> StartDirectAsync(
        ClaimsPrincipal user, StartDirectMessageDto input, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        if (input.UserId is not { } otherId)
        {
            return ServiceFailure.Invalid(nameof(StartDirectMessageDto.UserId), "Choose who to message.");
        }

        if (otherId == userId)
        {
            return ServiceFailure.Invalid(nameof(StartDirectMessageDto.UserId), "You can't send a direct message to yourself.");
        }

        // Only people at the user's own property are visible here.
        var other = await db.Users
            .Where(u => u.Id == otherId)
            .Select(u => new { u.OrganizationId, u.PropertyId })
            .SingleOrDefaultAsync(cancellationToken);
        if (other is null)
        {
            return ServiceFailure.Invalid(nameof(StartDirectMessageDto.UserId), "Choose someone from the list.");
        }

        var key = ConversationKeys.Direct(userId, otherId);
        var id = await db.Conversations.Where(c => c.Key == key).Select(c => (Guid?)c.Id).SingleOrDefaultAsync(cancellationToken);
        if (id is null)
        {
            var conversation = new Conversation
            {
                OrganizationId = other.OrganizationId,
                PropertyId = other.PropertyId,
                Kind = ConversationKind.Direct,
                Key = key,
            };
            conversation.Members.Add(NewMember(userId, lastReadAt: Now()));
            conversation.Members.Add(NewMember(otherId, lastReadAt: null));
            db.Conversations.Add(conversation);

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                id = conversation.Id;
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex, ConversationConfiguration.KeyIndexName))
            {
                // The other person started it at the same moment. Theirs is the one.
                db.ChangeTracker.Clear();
                id = await db.Conversations.Where(c => c.Key == key).Select(c => c.Id).SingleAsync(cancellationToken);
            }

            ConversationMember NewMember(Guid memberId, DateTimeOffset? lastReadAt) => new()
            {
                OrganizationId = other.OrganizationId,
                PropertyId = other.PropertyId,
                UserId = memberId,
                LastReadAt = lastReadAt,
            };
        }

        return (await GetConversationAsync(user, id.Value, cancellationToken))!;
    }

    /// <summary>The conversations the user can see: every channel, and the direct messages they're in.</summary>
    private IQueryable<Conversation> VisibleTo(Guid userId) =>
        db.Conversations.Where(c => c.Kind != ConversationKind.Direct || c.Members.Any(m => m.UserId == userId));

    /// <summary>
    /// Moves the user's read position in the conversation forward to <paramref name="readAt"/>,
    /// adding one if they have none yet (their first read of a channel). It never moves back.
    /// </summary>
    private async Task MoveReadPositionAsync(
        Guid conversationId, Guid userId, Guid organizationId, Guid propertyId, DateTimeOffset readAt, CancellationToken cancellationToken)
    {
        var member = await db.ConversationMembers
            .SingleOrDefaultAsync(m => m.ConversationId == conversationId && m.UserId == userId, cancellationToken);

        if (member is null)
        {
            db.ConversationMembers.Add(new ConversationMember
            {
                OrganizationId = organizationId,
                PropertyId = propertyId,
                ConversationId = conversationId,
                UserId = userId,
                LastReadAt = readAt,
            });
        }
        else if (member.LastReadAt is null || member.LastReadAt < readAt)
        {
            member.LastReadAt = readAt;
        }
        else
        {
            return;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, ConversationMemberConfiguration.KeyName))
        {
            // Another request added the row a moment ago (two devices opening the channel at once). Move that one instead.
            db.ChangeTracker.Clear();
            await db.ConversationMembers
                .Where(m => m.ConversationId == conversationId && m.UserId == userId && (m.LastReadAt == null || m.LastReadAt < readAt))
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.LastReadAt, readAt), cancellationToken);
        }
    }

    /// <summary>
    /// The time now, to the microsecond. PostgreSQL keeps microseconds, so a message returned
    /// straight after sending has exactly the time that's stored, and paging from it skips nothing.
    /// </summary>
    private DateTimeOffset Now()
    {
        var now = time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }

    private static bool IsUniqueViolation(DbUpdateException ex, string constraintName) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres
        && postgres.ConstraintName == constraintName;

    /// <summary>Whoever can see the conversation: the whole property for a channel, only the two people for a direct message.</summary>
    private IInnSideClient RecipientsOf(ConversationKind kind, Guid propertyId, IReadOnlyList<Guid> memberIds) =>
        kind == ConversationKind.Direct
            ? hub.Clients.Groups(memberIds.Select(HubGroups.User).ToList())
            : hub.Clients.Group(HubGroups.Property(propertyId));

    /// <summary>
    /// Tells whoever can see the conversation about a new or deleted message. The change is already
    /// saved, so a failure here is only logged.
    /// </summary>
    private async Task PublishAsync(
        ConversationKind kind, Guid propertyId, IReadOnlyList<Guid> memberIds, Guid messageId, Func<IInnSideClient, Task> push)
    {
        try
        {
            await push(RecipientsOf(kind, propertyId, memberIds));
        }
        catch (Exception ex)
        {
            // Clients that miss the event catch up when they reload.
            logger.LogWarning(ex, "Couldn't push a change to message {Id}.", messageId);
        }
    }

    /// <summary>
    /// Projects conversations to how the user sees them, in one query. Unread messages are other
    /// people's messages after the user's read position, or all of them if the user has none.
    /// Deleted messages don't count, and come without their text.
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
                        m.DeletedAt == null ? m.Text : "",
                        m.CreatedAt,
                        m.DeletedAt != null))
                    .FirstOrDefault(),
                x.Conversation.Messages.Count(m =>
                    m.SenderId != userId && m.DeletedAt == null && (x.LastReadAt == null || m.CreatedAt > x.LastReadAt)),
                x.LastReadAt))
            .ToListAsync(cancellationToken);
}
