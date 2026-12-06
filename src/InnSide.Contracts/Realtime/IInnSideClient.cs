using InnSide.Contracts.Messaging;
using InnSide.Contracts.Requests;
using InnSide.Contracts.Rooms;
using InnSide.Contracts.ShiftLog;

namespace InnSide.Contracts.Realtime;

/// <summary>
/// Events the server pushes to clients over the SignalR hub at <see cref="ApiRoutes.Hub"/>.
/// Each connection joins a group for its property, its department and its user.
/// Each feature phase adds its events here; the server sends them only after SaveChanges succeeds.
/// </summary>
public interface IInnSideClient
{
    /// <summary>
    /// A request was created, claimed, completed, cancelled or commented on. Sent to the whole
    /// property: each client decides whether to alert (its department's queue, or its own request).
    /// </summary>
    Task RequestChanged(RequestChangedEvent change);

    /// <summary>Someone posted a room update. Sent to the whole property, so every open board updates.</summary>
    Task RoomUpdated(RoomUpdatedEvent update);

    /// <summary>
    /// A shift note was posted or acknowledged. Sent to the whole property: each client works out
    /// whether it's for them (its department, or everyone).
    /// </summary>
    Task ShiftNoteChanged(ShiftNoteChangedEvent change);

    /// <summary>
    /// Someone posted a message. Channel messages go to the whole property; direct messages go
    /// only to the two people in the conversation.
    /// </summary>
    Task MessageCreated(MessageCreatedEvent message);

    /// <summary>The user read a conversation, maybe on another device. Sent to that user only, so every device clears its badge.</summary>
    Task ConversationRead(ConversationReadEvent read);
}
