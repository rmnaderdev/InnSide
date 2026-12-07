namespace InnSide.Web.Features.Messaging;

/// <summary>
/// The <see cref="Conversation.Key"/> of each conversation. A direct message's key lists its two
/// people in a fixed order, so it's the same whichever of them starts it.
/// </summary>
public static class ConversationKeys
{
    public const string AllStaff = "all-staff";

    public static string Department(Guid departmentId) => $"department:{departmentId}";

    public static string Direct(Guid userId, Guid otherUserId) =>
        userId.CompareTo(otherUserId) < 0
            ? $"direct:{userId}:{otherUserId}"
            : $"direct:{otherUserId}:{userId}";
}
