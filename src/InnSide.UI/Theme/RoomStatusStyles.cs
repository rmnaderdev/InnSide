using InnSide.Contracts.Rooms;
using MudBlazor;

namespace InnSide.UI.Theme;

/// <summary>
/// How each room status looks (docs/DESIGN.md "Room status"): always a color, an icon and a label.
/// The colors are CSS classes in wwwroot/app.css that set <c>--innside-room-tint</c>,
/// <c>--innside-room-text</c>, <c>--innside-room-border</c> and <c>--innside-room-strong</c>.
/// A room nobody has posted a status for shows as Not started.
/// </summary>
public static class RoomStatusStyles
{
    /// <summary>The statuses in the order Room detail offers them.</summary>
    public static readonly IReadOnlyList<RoomStatus> All =
        [RoomStatus.NotStarted, RoomStatus.Started, RoomStatus.Inspecting, RoomStatus.Ready, RoomStatus.NeedsMaintenance];

    /// <summary>The full label: buttons, history, desktop chips.</summary>
    public static string Label(RoomStatus? status) => status switch
    {
        RoomStatus.Started => "Started",
        RoomStatus.Inspecting => "Inspecting",
        RoomStatus.Ready => "Ready",
        RoomStatus.NeedsMaintenance => "Needs maintenance",
        _ => "Not started",
    };

    /// <summary>The label on a room tile and the phone's count chips.</summary>
    public static string ShortLabel(RoomStatus? status) =>
        status == RoomStatus.NeedsMaintenance ? "Needs maint." : Label(status);

    public static string Icon(RoomStatus? status) => status switch
    {
        RoomStatus.Started => Icons.Material.Outlined.PlayCircle,
        RoomStatus.Inspecting => Icons.Material.Filled.Search,
        RoomStatus.Ready => Icons.Material.Outlined.CheckCircle,
        RoomStatus.NeedsMaintenance => Icons.Material.Outlined.Build,
        _ => Icons.Material.Filled.RadioButtonUnchecked,
    };

    public static string CssClass(RoomStatus? status) => status switch
    {
        RoomStatus.Started => "innside-room-started",
        RoomStatus.Inspecting => "innside-room-inspecting",
        RoomStatus.Ready => "innside-room-ready",
        RoomStatus.NeedsMaintenance => "innside-room-maintenance",
        _ => "innside-room-not-started",
    };
}
