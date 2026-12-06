using InnSide.Contracts.Rooms;
using InnSide.UI.Theme;

namespace InnSide.UI.Services;

/// <summary>How rooms read on the board and in Room detail.</summary>
public static class RoomText
{
    /// <summary>How long a tile keeps its green "just updated" ring.</summary>
    public static readonly TimeSpan FreshFor = TimeSpan.FromMinutes(1);

    /// <summary>A room's detail page, relative to the app's base, optionally with where Back should go.</summary>
    public static string Href(string number, int? fromRequest = null) =>
        fromRequest is { } request ? $"rooms/{Uri.EscapeDataString(number)}?request={request}" : $"rooms/{Uri.EscapeDataString(number)}";

    /// <summary>
    /// A tile's sub line (docs/DESIGN.md "Room board"): "Note: {text}" for a note-only update,
    /// "{author} · {age}" otherwise, or "No update yet".
    /// </summary>
    public static string SubLine(RoomSummaryDto room, PropertyClock clock) => room.Latest switch
    {
        null => "No update yet",
        { Status: null, Note: { } note } => $"Note: {note}",
        { } latest => $"{latest.Author.DisplayName} · {Age(latest.CreatedAt, clock)}",
    };

    /// <summary>"Room 305, Ready, Maria · just now", for screen readers.</summary>
    public static string AriaLabel(RoomSummaryDto room, PropertyClock clock) =>
        $"Room {room.Room.Name}, {RoomStatusStyles.Label(room.Status)}, {SubLine(room, clock)}";

    /// <summary>
    /// Who posted last and when, for Room detail's header next to the status chip:
    /// "Maria, 12 min ago", "Note from Alex, 5 min ago", or "No updates yet".
    /// </summary>
    public static string Latest(RoomSummaryDto room, Guid viewerId, PropertyClock clock)
    {
        if (room.Latest is not { } latest)
        {
            return "No updates yet";
        }

        var ago = clock.Ago(latest.CreatedAt);
        var mine = latest.Author.Id == viewerId;
        return latest.Status is null
            ? $"Note from {(mine ? "you" : latest.Author.DisplayName)}, {ago}"
            : $"{(mine ? "You" : latest.Author.DisplayName)}, {ago}";
    }

    /// <summary>Tiles are narrow, so "N min ago" drops the "ago" (as in the mockups: "Maria · 12 min").</summary>
    private static string Age(DateTimeOffset at, PropertyClock clock)
    {
        var ago = clock.Ago(at);
        return ago.EndsWith(" ago", StringComparison.Ordinal) ? ago[..^4] : ago;
    }
}
