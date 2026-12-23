using InnSide.Contracts.Messaging;
using InnSide.Contracts.Properties;

namespace InnSide.UI.Services;

/// <summary>One thing in a conversation's timeline: a day divider, the "New" divider, or a group of messages.</summary>
public abstract record ChatItem;

/// <summary>"Today · Sat, Dec 5": the messages after it were sent on <paramref name="Date"/>, in the property's time zone.</summary>
public sealed record DayDivider(DateOnly Date) : ChatItem;

/// <summary>The red "New" line before the first message the viewer hadn't read when they opened the conversation.</summary>
public sealed record NewDivider : ChatItem;

/// <summary>Consecutive messages from one person, shown under one name and time.</summary>
public sealed record MessageGroup(UserSummaryDto Sender, bool IsMine, IReadOnlyList<MessageDto> Messages) : ChatItem;

/// <summary>
/// Lays out a conversation's messages (docs/DESIGN.md "Conversation"): a divider at the start of
/// each day, a "New" divider before the first unread message, and consecutive messages from the
/// same person grouped together.
/// </summary>
public static class ChatTimeline
{
    /// <summary>Messages from the same person further apart than this start a new group, with its own time.</summary>
    public static readonly TimeSpan GroupGap = TimeSpan.FromMinutes(10);

    /// <param name="messages">Oldest first.</param>
    /// <param name="viewerId">The signed-in user. Their own messages are never unread.</param>
    /// <param name="lastReadAt">
    /// When the viewer had last read the conversation as they opened it, or null if never. The "New"
    /// divider goes before the first message from someone else after that, skipping deleted ones.
    /// </param>
    /// <param name="localDate">The property-local date a time falls on.</param>
    public static List<ChatItem> Build(
        IReadOnlyList<MessageDto> messages, Guid viewerId, DateTimeOffset? lastReadAt, Func<DateTimeOffset, DateOnly> localDate)
    {
        var items = new List<ChatItem>();
        DateOnly? day = null;
        MessageDto? previous = null;
        List<MessageDto>? group = null;
        var newPlaced = false;

        foreach (var message in messages)
        {
            var date = localDate(message.CreatedAt);
            var isFirstNew = !newPlaced
                && message.Sender.Id != viewerId
                && !message.IsDeleted
                && (lastReadAt is null || message.CreatedAt > lastReadAt);

            var startsGroup = previous is null
                || date != day
                || isFirstNew
                || message.Sender.Id != previous.Sender.Id
                || message.CreatedAt - previous.CreatedAt > GroupGap;

            if (date != day)
            {
                items.Add(new DayDivider(date));
                day = date;
            }

            if (isFirstNew)
            {
                items.Add(new NewDivider());
                newPlaced = true;
            }

            if (startsGroup)
            {
                group = [];
                items.Add(new MessageGroup(message.Sender, message.Sender.Id == viewerId, group));
            }

            group!.Add(message);
            previous = message;
        }

        return items;
    }
}
