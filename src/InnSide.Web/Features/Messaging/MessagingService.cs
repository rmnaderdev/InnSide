using System.Security.Claims;
using InnSide.Contracts.Messaging;
using InnSide.Contracts.Realtime;
using InnSide.Web.Data;
using InnSide.Web.Features.Auth;
using InnSide.Web.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InnSide.Web.Features.Messaging;

/// <summary>
/// Channels and direct messages. Everyone at a property can read and post in its channels (all
/// staff, and one per department); a direct message is visible only to its two people.
/// Unread counts come from how far each person has read (<see cref="ConversationMember.LastReadAt"/>).
/// </summary>
public sealed class MessagingService(
    InnSideDbContext db,
    IHubContext<InnSideHub, IInnSideClient> hub,
    TimeProvider time,
    ILogger<MessagingService> logger)
{
    /// <summary>The user's channels (all staff first, then departments in order), then direct messages, most recent first.</summary>
    public async Task<List<ConversationDto>> GetConversationsAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var property = await db.Properties.AsNoTracking().SingleAsync(p => p.Id == user.GetPropertyId(), cancellationToken);
        await ChannelSetup.EnsureChannelsAsync(db, property, time.GetUtcNow(), cancellationToken);

        var userId = user.GetUserId();
        var rows = await VisibleTo(userId)
            // An empty direct message (someone opened it and wrote nothing) stays out of the list.
            .Where(c => c.Kind != ConversationKind.Direct || c.Messages.Any())
            .ToRows(userId)
            .ToListAsync(cancellationToken);

        return rows
            .OrderBy(r => r.Kind)
            .ThenBy(r => r.Department?.SortOrder ?? 0)
            .ThenByDescending(r => r.LastMessage?.CreatedAt ?? r.CreatedAt)
            .Select(r => r.ToDto())
            .ToList();
    }

    public async Task<ServiceResult<ConversationDto>> GetConversationAsync(ClaimsPrincipal user, Guid conversationId, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        var row = await VisibleTo(userId).Where(c => c.Id == conversationId).ToRows(userId).SingleOrDefaultAsync(cancellationToken);
        return row is null ? NotFound() : row.ToDto();
    }

    /// <summary>
    /// A page of messages, oldest first: the newest ones, or those before the message
    /// <paramref name="before"/> ("Load earlier messages").
    /// </summary>
    public async Task<ServiceResult<MessagePageDto>> GetMessagesAsync(
        ClaimsPrincipal user, Guid conversationId, Guid? before, CancellationToken cancellationToken)
    {
        if (!await VisibleTo(user.GetUserId()).AnyAsync(c => c.Id == conversationId, cancellationToken))
        {
            return NotFound();
        }

        var messages = db.Messages.AsNoTracking().Where(m => m.ConversationId == conversationId);
        if (before is { } cursorId)
        {
            var cursor = await messages.Where(m => m.Id == cursorId).Select(m => (DateTimeOffset?)m.CreatedAt).SingleOrDefaultAsync(cancellationToken);
            if (cursor is not { } cursorAt)
            {
                return ServiceFailure.NotFound("That message isn't in this conversation.");
            }

            messages = messages.Where(m => m.CreatedAt < cursorAt);
        }

        var page = await messages
            .OrderByDescending(m => m.CreatedAt)
            .Take(MessageLimits.PageSize + 1)
            .Select(MessagingMapping.ToDtoExpression)
            .ToListAsync(cancellationToken);

        var hasMore = page.Count > MessageLimits.PageSize;
        var oldestFirst = page.Take(MessageLimits.PageSize).Reverse().ToList();
        return new MessagePageDto(oldestFirst, hasMore);
    }

    public async Task<ServiceResult<MessageDto>> SendAsync(
        ClaimsPrincipal user, Guid conversationId, SendMessageDto input, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        var conversation = await VisibleTo(userId)
            .Include(c => c.Members.Where(m => m.UserId == userId))
            .SingleOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
        if (conversation is null)
        {
            return NotFound();
        }

        var text = input.Text.Trim();
        if (text.Length == 0)
        {
            return ServiceFailure.Invalid(nameof(SendMessageDto.Text), "Write a message.");
        }

        var now = time.GetUtcNow();
        var message = new Message
        {
            OrganizationId = conversation.OrganizationId,
            PropertyId = conversation.PropertyId,
            ConversationId = conversation.Id,
            SenderId = userId,
            Text = text,
            CreatedAt = now,
        };
        db.Messages.Add(message);

        // Sending means they've read everything up to their own message.
        MarkRead(conversation, userId, now);

        if (!await TrySaveAsync(cancellationToken))
        {
            // Someone else's request added their member row first (a second tab, say). Their read
            // position doesn't matter here; send the message without it.
            db.ChangeTracker.Clear();
            db.Messages.Add(message);
            await db.SaveChangesAsync(cancellationToken);
        }

        var dto = await db.Messages.AsNoTracking().Where(m => m.Id == message.Id).Select(MessagingMapping.ToDtoExpression).SingleAsync(cancellationToken);
        await PublishAsync(conversation, dto, cancellationToken);
        return dto;
    }

    /// <summary>Marks the conversation read up to its newest message, and tells the user's other devices.</summary>
    public async Task<ServiceResult<ConversationReadEvent>> MarkReadAsync(ClaimsPrincipal user, Guid conversationId, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();

        for (var attempt = 0; ; attempt++)
        {
            var conversation = await VisibleTo(userId)
                .Include(c => c.Members.Where(m => m.UserId == userId))
                .SingleOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
            if (conversation is null)
            {
                return NotFound();
            }

            var newest = await db.Messages
                .Where(m => m.ConversationId == conversationId)
                .MaxAsync(m => (DateTimeOffset?)m.CreatedAt, cancellationToken);
            var readAt = MarkRead(conversation, userId, newest ?? time.GetUtcNow());

            if (await TrySaveAsync(cancellationToken) || attempt > 0)
            {
                var read = new ConversationReadEvent(conversationId, readAt);
                try
                {
                    await hub.Clients.Group(HubGroups.User(userId)).ConversationRead(read);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Couldn't push the read position for conversation {ConversationId}.", conversationId);
                }

                return read;
            }

            // Two devices marked it read at once and the other created the member row: retry as an update.
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>Opens a direct message with <paramref name="otherUserId"/>, creating it the first time.</summary>
    public async Task<ServiceResult<ConversationDto>> StartDirectAsync(ClaimsPrincipal user, Guid otherUserId, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        if (otherUserId == userId)
        {
            return ServiceFailure.Invalid(nameof(StartDirectMessageDto.UserId), "Choose someone else to message.");
        }

        // Users are scoped to the property, so someone elsewhere isn't found.
        var other = await db.Users.AnyAsync(u => u.Id == otherUserId, cancellationToken);
        if (!other)
        {
            return ServiceFailure.Invalid(nameof(StartDirectMessageDto.UserId), "That person isn't at this property.");
        }

        var key = ConversationKeys.Direct(userId, otherUserId);
        if (!await db.Conversations.AnyAsync(c => c.Key == key, cancellationToken))
        {
            var property = await db.Properties.SingleAsync(p => p.Id == user.GetPropertyId(), cancellationToken);
            var conversation = new Conversation
            {
                OrganizationId = property.OrganizationId,
                PropertyId = property.Id,
                Kind = ConversationKind.Direct,
                Key = key,
                CreatedAt = time.GetUtcNow(),
            };
            foreach (var memberId in new[] { userId, otherUserId })
            {
                conversation.Members.Add(new ConversationMember
                {
                    OrganizationId = property.OrganizationId,
                    PropertyId = property.Id,
                    UserId = memberId,
                });
            }

            db.Conversations.Add(conversation);

            // If both people start it at once, the other request's conversation wins.
            await TrySaveAsync(cancellationToken);
            db.ChangeTracker.Clear();
        }

        var row = await VisibleTo(userId).Where(c => c.Key == key).ToRows(userId).SingleAsync(cancellationToken);
        return row.ToDto();
    }

    /// <summary>Everyone at the property, by department and then name, for the new direct message picker.</summary>
    public async Task<List<PersonDto>> GetPeopleAsync(CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking()
            .OrderBy(u => u.Department.SortOrder)
            .ThenBy(u => u.DisplayName)
            .Select(u => new PersonDto(u.Id, u.DisplayName, new(u.Department.Id, u.Department.Name, u.Department.Kind), u.JobTitle))
            .ToListAsync(cancellationToken);

    /// <summary>Channels, and the direct messages the user is in.</summary>
    private IQueryable<Conversation> VisibleTo(Guid userId) =>
        db.Conversations.Where(c => c.Kind != ConversationKind.Direct || c.Members.Any(m => m.UserId == userId));

    /// <summary>Moves the user's read position forward (never back) to <paramref name="readAt"/>, adding their member row if needed.</summary>
    private static DateTimeOffset MarkRead(Conversation conversation, Guid userId, DateTimeOffset readAt)
    {
        var member = conversation.Members.SingleOrDefault(m => m.UserId == userId);
        if (member is null)
        {
            member = new ConversationMember
            {
                OrganizationId = conversation.OrganizationId,
                PropertyId = conversation.PropertyId,
                UserId = userId,
            };
            conversation.Members.Add(member);
        }

        if (member.LastReadAt is not { } previous || previous < readAt)
        {
            member.LastReadAt = readAt;
        }

        return member.LastReadAt.Value;
    }

    /// <summary>Saves, returning false (with nothing saved) on a unique violation from a concurrent request.</summary>
    private async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }

    /// <summary>Channel messages go to the whole property; a direct message only to its two people.</summary>
    private async Task PublishAsync(Conversation conversation, MessageDto message, CancellationToken cancellationToken)
    {
        var created = new MessageCreatedEvent(conversation.Id, conversation.Kind, message);
        try
        {
            if (conversation.Kind == ConversationKind.Direct)
            {
                var memberIds = await db.ConversationMembers
                    .Where(m => m.ConversationId == conversation.Id)
                    .Select(m => m.UserId)
                    .ToListAsync(cancellationToken);
                await hub.Clients.Groups(memberIds.ConvertAll(HubGroups.User)).MessageCreated(created);
            }
            else
            {
                await hub.Clients.Group(HubGroups.Property(conversation.PropertyId)).MessageCreated(created);
            }
        }
        catch (Exception ex)
        {
            // The message is saved; clients that miss the event catch up when they reload.
            logger.LogWarning(ex, "Couldn't push message {MessageId}.", message.Id);
        }
    }

    private static ServiceFailure NotFound() => ServiceFailure.NotFound("That conversation doesn't exist.");
}
