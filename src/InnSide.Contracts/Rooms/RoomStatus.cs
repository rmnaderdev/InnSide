using System.Text.Json.Serialization;

namespace InnSide.Contracts.Rooms;

/// <summary>
/// The one-tap room updates. These are messages between departments, not the official
/// housekeeping status: the PMS still holds that.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<RoomStatus>))]
public enum RoomStatus
{
    NotStarted,
    Started,
    Inspecting,
    Ready,
    NeedsMaintenance,
}
