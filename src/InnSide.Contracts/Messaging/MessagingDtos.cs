using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using InnSide.Contracts.Properties;

namespace InnSide.Contracts.Messaging;

public static class MessageLimits
{
    public const int TextMaxLength = 2000;

    /// <summary>How many messages a conversation loads at a time ("Load earlier messages").</summary>
    public const int PageSize = 30;
}

[JsonConverter(typeof(JsonStringEnumConverter<ConversationKind>))]
public enum ConversationKind
{
    /// <summary>The all-staff channel: everyone at the property.</summary>
    AllStaff,

    /// <summary>A department's channel. Anyone at the property can read and post.</summary>
    Department,

    /// <summary>A private conversation between two people.</summary>
    Direct,
}

/// <summary>Someone at the property, for the new direct message picker and direct message headers.</summary>
public sealed record PersonDto(Guid Id, string DisplayName, DepartmentDto Department, string? JobTitle);

public sealed record MessageDto(Guid Id, Guid ConversationId, UserSummaryDto Sender, string Text, DateTimeOffset CreatedAt);

/// <summary>A conversation as the signed-in user sees it: its name, last message and their unread count.</summary>
/// <param name="Name">"All staff", the department's name, or the other person's name.</param>
/// <param name="Department">For a department channel.</param>
/// <param name="OtherPerson">For a direct message: the other person.</param>
/// <param name="LastReadAt">When the user last read it, or null if they never have. Marks the "New" divider.</param>
public sealed record ConversationDto(
    Guid Id,
    ConversationKind Kind,
    string Name,
    DepartmentDto? Department,
    PersonDto? OtherPerson,
    MessageDto? LastMessage,
    int UnreadCount,
    DateTimeOffset? LastReadAt);

/// <summary>A page of a conversation's messages, oldest first.</summary>
/// <param name="HasMore">Whether there are earlier messages to load.</param>
public sealed record MessagePageDto(IReadOnlyList<MessageDto> Messages, bool HasMore);

public sealed class SendMessageDto
{
    [Required(ErrorMessage = "Write a message.")]
    [StringLength(MessageLimits.TextMaxLength, ErrorMessage = "Keep messages under 2,000 characters.")]
    public string Text { get; set; } = "";
}

public sealed class StartDirectMessageDto
{
    public Guid UserId { get; set; }
}

/// <summary>
/// A message was posted. Sent to the whole property for channels, and to the two people for a
/// direct message.
/// </summary>
public sealed record MessageCreatedEvent(Guid ConversationId, ConversationKind Kind, MessageDto Message);

/// <summary>The user read a conversation (on any of their devices). Sent to that user only.</summary>
public sealed record ConversationReadEvent(Guid ConversationId, DateTimeOffset LastReadAt);
