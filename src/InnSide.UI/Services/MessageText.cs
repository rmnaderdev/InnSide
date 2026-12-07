using System.Globalization;
using InnSide.Contracts.Messaging;

namespace InnSide.UI.Services;

/// <summary>How conversations read in lists (docs/DESIGN.md "Messages").</summary>
public static class MessageText
{
    public static string Href(ConversationSummaryDto conversation) => $"messages/{conversation.Id}";

    /// <summary>
    /// The latest message as a one-line preview: "You: text" for the user's own, "Name: text" in a
    /// channel, and just the text in a direct message, where it's clear who sent it.
    /// </summary>
    public static string Preview(ConversationSummaryDto conversation, Guid viewerId) => conversation.LastMessage switch
    {
        null => "No messages yet",
        var message when message.Sender.Id == viewerId => $"You: {message.Text}",
        var message when conversation.Kind == ConversationKind.Direct => message.Text,
        var message => $"{message.Sender.DisplayName}: {message.Text}",
    };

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
