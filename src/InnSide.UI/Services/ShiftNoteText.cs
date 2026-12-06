using System.Globalization;
using InnSide.Contracts.Properties;
using InnSide.Contracts.ShiftLog;
using MudBlazor;

namespace InnSide.UI.Services;

/// <summary>How shift notes read (docs/DESIGN.md "Shift log").</summary>
public static class ShiftNoteText
{
    /// <summary>"To everyone" or "To Housekeeping".</summary>
    public static string Audience(ShiftNoteDto note) => note.Audience is { } department ? $"To {department.Name}" : "To everyone";

    /// <summary>A shift date in group headings and the page subtitle, e.g. "Fri, Dec 4".</summary>
    public static string Date(DateOnly date) => date.ToString("ddd, MMM d", CultureInfo.InvariantCulture);

    /// <summary>A clock time, e.g. "2:14 AM". The shift log always shows clock times.</summary>
    public static string Time(DateTime propertyLocal) => propertyLocal.ToString("h:mm tt", CultureInfo.InvariantCulture);

    /// <summary>
    /// A clock time with the day when it isn't today: "2:14 AM", "Sat 2:14 AM" within the week,
    /// then "Nov 28, 2:14 AM". For must-read cards, which sit outside the shift headings.
    /// </summary>
    public static string DayAndTime(DateTime propertyLocal, DateTime propertyNow) =>
        (propertyNow.Date - propertyLocal.Date).Days switch
        {
            <= 0 => Time(propertyLocal),
            < 7 => $"{propertyLocal.ToString("ddd", CultureInfo.InvariantCulture)} {Time(propertyLocal)}",
            _ => $"{propertyLocal.ToString("MMM d", CultureInfo.InvariantCulture)}, {Time(propertyLocal)}",
        };

    /// <summary>A moon for overnight shifts, a sunset for ones that end late, a sun otherwise.</summary>
    public static string ShiftIcon(ShiftDto shift) =>
        shift.End < shift.Start ? Icons.Material.Outlined.DarkMode
        : shift.Start.Hour >= 12 ? Icons.Material.Outlined.WbTwilight
        : Icons.Material.Outlined.LightMode;

    /// <summary>
    /// "Dave and Jordan · 2 of 4 acknowledged", with the viewer last as "you"
    /// ("Dave, Jordan and you · 3 of 4 acknowledged"), or "0 of 4 acknowledged".
    /// </summary>
    public static string Acknowledgments(ShiftNoteDto note, Guid viewerId)
    {
        var count = note.Acknowledgments.Count;
        // Someone who moved departments after acknowledging still counts.
        var tally = $"{count} of {Math.Max(count, note.AudienceCount)} acknowledged";
        if (count == 0)
        {
            return tally;
        }

        var names = note.Acknowledgments
            .OrderBy(a => a.User.Id == viewerId)
            .ThenBy(a => a.AcknowledgedAt)
            .Select(a => a.User.Id == viewerId ? "you" : a.User.DisplayName)
            .ToList();

        return $"{JoinNames(names)} · {tally}";
    }

    /// <summary>"Dave", "Dave and Jordan", "Dave, Jordan and you", "Dave, Jordan and 3 others".</summary>
    private static string JoinNames(IReadOnlyList<string> names) => names.Count switch
    {
        1 => names[0],
        2 => $"{names[0]} and {names[1]}",
        3 => $"{names[0]}, {names[1]} and {names[2]}",
        _ => $"{names[0]}, {names[1]} and {names.Count - 2} others",
    };
}
