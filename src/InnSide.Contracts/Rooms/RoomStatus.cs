using System.Text.Json.Serialization;

namespace InnSide.Contracts.Rooms;

/// <summary>
/// A room update one department posts for another, mostly Housekeeping for the front desk.
/// It's a message between teams: the PMS still holds the official room status.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<RoomStatus>))]
public enum RoomStatus
{
    /// <summary>Also how a room with no updates shows.</summary>
    NotStarted,
    Started,
    Inspecting,
    Ready,
    NeedsMaintenance,
}
