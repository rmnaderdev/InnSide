using System.Globalization;
using InnSide.Contracts.ShiftLog;

namespace InnSide.UI.Services;

/// <summary>How shift notes read on the Shift log and Home (docs/DESIGN.md "Shift log").</summary>
public static class ShiftNoteText
{
    /// <summary>"To everyone" or "To Housekeeping".</summary>
    public static string Audience(ShiftNoteDto note) =>
        note.Audience is { } department ? $"To {department.Name}" : "To everyone";

    /// <summary>A shift date as group headings and filters show it, e.g. "Fri, Dec 4".</summary>
    public static string Date(DateOnly date) => date.ToString("ddd, MMM d", CultureInfo.InvariantCulture);

    /// <summary>
    /// Who has acknowledged a must-read note: "Dave and Jordan · 2 of 4 acknowledged", or
    /// "Dave, Jordan and you · 3 of 4 acknowledged" once the viewer has. The viewer comes last.
    /// </summary>
    public static string Acknowledged(ShiftNoteDto note, Guid viewerId)
    {
        var count = $"{note.Acknowledgments.Count} of {note.AudienceSize} acknowledged";
        if (note.Acknowledgments.Count == 0)
        {
            return $"Nobody yet · {count}";
        }

        var names = note.Acknowledgments
            .OrderBy(a => a.User.Id == viewerId)
            .Select(a => a.User.Id == viewerId ? "you" : a.User.DisplayName)
            .ToList();

        return $"{JoinNames(names)} · {count}";
    }

    /// <summary>"Dave", "Dave and Jordan", "Dave, Jordan and you", or "Dave, Jordan and 3 others".</summary>
    private static string JoinNames(IReadOnlyList<string> names) => names.Count switch
    {
        1 => names[0],
        2 => $"{names[0]} and {names[1]}",
        3 => $"{names[0]}, {names[1]} and {names[2]}",
        _ => $"{names[0]}, {names[1]} and {names.Count - 2} others",
    };
}
