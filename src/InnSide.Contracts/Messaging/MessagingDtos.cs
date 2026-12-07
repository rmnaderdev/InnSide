using System.Text.Json.Serialization;
using InnSide.Contracts.Properties;

namespace InnSide.Contracts.Messaging;

/// <summary>Field lengths shared by the API's validation and the database columns.</summary>
public static class MessageLimits
{
    public const int TextMaxLength = 1000;
}

/// <summary>A conversation as the signed-in user sees it: the Messages list, Home, and the top of a conversation.</summary>
/// <param name="Department">For a department channel, its department; null otherwise.</param>
/// <param name="OtherPerson">For a direct message, the person the user is talking to; null otherwise.</param>
/// <param name="LastMessage">The latest message, or null if there are none yet.</param>
/// <param name="UnreadCount">Messages from other people after <paramref name="LastReadAt"/>.</param>
/// <param name="LastReadAt">When the user last read it, or null if they never have. The "New" divider goes after it.</param>
public sealed record ConversationSummaryDto(
    Guid Id,
    ConversationKind Kind,
    DepartmentDto? Department,
    UserSummaryDto? OtherPerson,
    MessageDto? LastMessage,
    int UnreadCount,
    DateTimeOffset? LastReadAt)
{
    /// <summary>"All staff", the department's name, or the other person's name.</summary>
    [JsonIgnore]
    public string Name => Kind switch
    {
        ConversationKind.AllStaff => "All staff",
        ConversationKind.Department => Department?.Name ?? "",
        _ => OtherPerson?.DisplayName ?? "",
    };
}

public sealed record MessageDto(Guid Id, Guid ConversationId, UserSummaryDto Sender, string Text, DateTimeOffset CreatedAt);

/// <summary>A page of a conversation's messages, oldest first.</summary>
/// <param name="HasMore">Whether there are older messages before this page.</param>
public sealed record MessagePageDto(IReadOnlyList<MessageDto> Messages, bool HasMore);
