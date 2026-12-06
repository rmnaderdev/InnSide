using System.Globalization;
using InnSide.Contracts.Messaging;
using MudBlazor;

namespace InnSide.UI.Services;

/// <summary>How conversations and messages read (docs/DESIGN.md "Messages", "Conversation").</summary>
public static class MessageText
{
    public static string Href(Guid conversationId) => $"messages/{conversationId}";

    /// <summary>A list row's time: "6:55 AM" today, the weekday within the week ("Fri"), then "Nov 28".</summary>
    public static string ListTime(DateTime propertyLocal, DateTime propertyNow) =>
        (propertyNow.Date - propertyLocal.Date).Days switch
        {
            <= 0 => Time(propertyLocal),
            < 7 => propertyLocal.ToString("ddd", CultureInfo.InvariantCulture),
            _ => propertyLocal.ToString("MMM d", CultureInfo.InvariantCulture),
        };

    /// <summary>A message's clock time, e.g. "6:55 AM". Chat always shows clock times.</summary>
    public static string Time(DateTime propertyLocal) => propertyLocal.ToString("h:mm tt", CultureInfo.InvariantCulture);

    /// <summary>"Today · Sat, Dec 5", "Yesterday · Fri, Dec 4", then "Thu, Dec 3".</summary>
    public static string Day(DateOnly day, DateOnly today)
    {
        var date = day.ToString("ddd, MMM d", CultureInfo.InvariantCulture);
        return (today.DayNumber - day.DayNumber) switch
        {
            0 => $"Today · {date}",
            1 => $"Yesterday · {date}",
            _ => date,
        };
    }

    /// <summary>"Jordan: Inspection walk at 10" in a channel, "You: …" for the user's own, just the text in a direct message.</summary>
    public static string Preview(ConversationDto conversation, Guid viewerId) => conversation.LastMessage switch
    {
        null => "No messages yet",
        { } last when last.Sender.Id == viewerId => $"You: {last.Text}",
        { } last when conversation.Kind == ConversationKind.Direct => last.Text,
        { } last => $"{FirstName(last.Sender.DisplayName)}: {last.Text}",
    };

    /// <summary>The conversation header's subtitle, e.g. "Department channel · anyone can post".</summary>
    public static string Subtitle(ConversationDto conversation) => conversation.Kind switch
    {
        ConversationKind.AllStaff => "Everyone at the property · anyone can post",
        ConversationKind.Department => "Department channel · anyone can post",
        _ => $"{conversation.OtherPerson?.JobTitle ?? conversation.OtherPerson?.Department.Name} · private to you two",
    };

    /// <summary>The composer's placeholder: "Message #Housekeeping", "Message Alex".</summary>
    public static string Placeholder(ConversationDto conversation) =>
        conversation.Kind == ConversationKind.Direct ? $"Message {conversation.Name}" : $"Message #{conversation.Name}";

    public static string ChannelIcon(ConversationKind kind) =>
        kind == ConversationKind.AllStaff ? Icons.Material.Outlined.Groups : Icons.Material.Filled.Tag;

    private static string FirstName(string displayName) => displayName.Split(' ', 2)[0];
}
