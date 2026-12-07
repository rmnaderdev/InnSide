using System.Text.Json.Serialization;

namespace InnSide.Contracts.Messaging;

/// <summary>
/// The kinds of conversation. Everyone at the property can read and post in the All staff channel
/// and in every department's channel. A direct message is between two people, and only they see it.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ConversationKind>))]
public enum ConversationKind
{
    AllStaff,
    Department,
    Direct,
}
