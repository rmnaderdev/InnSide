using InnSide.Contracts.Rooms;
using MudBlazor;

namespace InnSide.UI.Theme;

/// <summary>
/// How each room status looks (docs/DESIGN.md "Room status"): always a color, an icon and a label.
/// The colors are CSS classes in wwwroot/app.css that set <c>--innside-room-bg</c>,
/// <c>--innside-room-text</c>, <c>--innside-room-border</c> and <c>--innside-room-strong</c>
/// (the color for bars and selected buttons).
/// </summary>
public static class RoomStatusStyles
{
    /// <summary>The order the board's count chips and floor summaries list statuses in.</summary>
    public static readonly IReadOnlyList<RoomStatus> BoardOrder =
        [RoomStatus.Ready, RoomStatus.Started, RoomStatus.Inspecting, RoomStatus.NeedsMaintenance, RoomStatus.NotStarted];

    public static string CssClass(RoomStatus status) => status switch
    {
        RoomStatus.Ready => "innside-room-ready",
        RoomStatus.Started => "innside-room-started",
        RoomStatus.Inspecting => "innside-room-inspecting",
        RoomStatus.NeedsMaintenance => "innside-room-needs-maintenance",
        _ => "innside-room-not-started",
    };

    /// <summary>The full label, e.g. "Needs maintenance".</summary>
    public static string Label(RoomStatus status) => status switch
    {
        RoomStatus.Ready => "Ready",
        RoomStatus.Started => "Started",
        RoomStatus.Inspecting => "Inspecting",
        RoomStatus.NeedsMaintenance => "Needs maintenance",
        _ => "Not started",
    };

    /// <summary>The label where space is tight, such as a room tile: "Needs maint.".</summary>
    public static string ShortLabel(RoomStatus status) =>
        status == RoomStatus.NeedsMaintenance ? "Needs maint." : Label(status);

    public static string Icon(RoomStatus status) => status switch
    {
        RoomStatus.Ready => Icons.Material.Outlined.CheckCircle,
        RoomStatus.Started => Icons.Material.Outlined.PlayCircle,
        RoomStatus.Inspecting => Icons.Material.Outlined.Search,
        RoomStatus.NeedsMaintenance => Icons.Material.Outlined.Build,
        _ => Icons.Material.Outlined.RadioButtonUnchecked,
    };
}
