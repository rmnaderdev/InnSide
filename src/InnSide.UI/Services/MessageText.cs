using System.Globalization;
using InnSide.Contracts.Messaging;

namespace InnSide.UI.Services;

/// <summary>How conversations read in lists (docs/DESIGN.md "Messages").</summary>
public static class MessageText
{
    /// <summary>Shown in place of a deleted message's text.</summary>
    public const string Deleted = "Message deleted";

    public static string Href(ConversationSummaryDto conversation) => $"messages/{conversation.Id}";

    /// <summary>
    /// The latest message as a one-line preview: "You: text" for the user's own, "Name: text" in a
    /// channel, and just the text in a direct message, where it's clear who sent it. A deleted one
    /// reads the same everywhere.
    /// </summary>
    public static string Preview(ConversationSummaryDto conversation, Guid viewerId) => conversation.LastMessage switch
    {
        null => "No messages yet",
        { IsDeleted: true } => Deleted,
        var message when message.Sender.Id == viewerId => $"You: {message.Text}",
        var message when conversation.Kind == ConversationKind.Direct => message.Text,
        var message => $"{message.Sender.DisplayName}: {message.Text}",
    };

    /// <summary>The line under a conversation's name: what kind it is and who can post.</summary>
    public static string Subtitle(ConversationSummaryDto conversation, string propertyName) => conversation.Kind switch
    {
        ConversationKind.AllStaff => $"All-staff channel · everyone at {propertyName}",
        ConversationKind.Department => "Department channel · anyone can post",
        _ => $"{conversation.OtherPerson?.Department.Name} · direct message",
    };

    /// <summary>Who's typing: "Maria is typing…", "Maria and Alex are typing…", then "Several people are typing…". Empty for nobody.</summary>
    public static string Typing(IReadOnlyCollection<string> names) => names.Count switch
    {
        0 => "",
        1 => $"{names.First()} is typing…",
        2 => $"{names.First()} and {names.Last()} are typing…",
        _ => "Several people are typing…",
    };

    /// <summary>A day divider in a conversation: "Today · Sat, Dec 5", "Yesterday · Fri, Dec 4", then "Thu, Dec 3".</summary>
    public static string Day(PropertyClock clock, DateOnly date)
    {
        var today = DateOnly.FromDateTime(clock.Now);
        var label = date.ToString("ddd, MMM d", CultureInfo.InvariantCulture);

        return date == today ? $"Today · {label}"
            : date == today.AddDays(-1) ? $"Yesterday · {label}"
            : label;
    }

    /// <summary>When the latest message was sent: the clock time today, the weekday this week ("Fri"), then the date.</summary>
    public static string ListTime(PropertyClock clock, DateTimeOffset value)
    {
        var local = clock.ToPropertyTime(value);
        var daysAgo = (clock.Now.Date - local.Date).Days;

        return daysAgo switch
        {
            <= 0 => local.ToString("h:mm tt", CultureInfo.InvariantCulture),
            < 7 => local.ToString("ddd", CultureInfo.InvariantCulture),
            _ => local.ToString("MMM d", CultureInfo.InvariantCulture),
        };
    }
}
