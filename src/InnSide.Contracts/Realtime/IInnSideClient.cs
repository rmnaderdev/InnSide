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

    /// <summary>
    /// An urgent request has waited too long and nobody has claimed it. Sent to the whole property:
    /// each client decides whether to alert.
    /// </summary>
    Task RequestOverdue(RequestSummaryDto request);

    /// <summary>Someone posted a room update. Sent to the whole property, so every open board updates live.</summary>
    Task RoomUpdated(RoomUpdatedEvent update);

    /// <summary>
    /// A shift note was written or acknowledged. Sent to the whole property: each client decides
    /// whether it's in the note's audience and still has to acknowledge it.
    /// </summary>
    Task ShiftNoteChanged(ShiftNoteChangedEvent change);

    /// <summary>
    /// Someone sent a message. A channel message goes to the whole property; a direct message goes
    /// only to its two people. Each client works out whether it's unread.
    /// </summary>
    Task MessageCreated(MessageCreatedEvent created);

    /// <summary>Someone deleted their message. Sent to the same people as <see cref="MessageCreated"/>.</summary>
    Task MessageDeleted(MessageDeletedEvent deleted);

    /// <summary>
    /// Someone is typing a message. Sent to the same people as <see cref="MessageCreated"/>, and
    /// repeated every few seconds while they type; there's no event for stopping.
    /// </summary>
    Task UserTyping(UserTypingEvent typing);

    /// <summary>A manager reset the demo data. Sent to the whole property: every client reloads.</summary>
    Task DemoDataReset();
}
