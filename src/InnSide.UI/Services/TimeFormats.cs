using InnSide.Contracts.Properties;

namespace InnSide.UI.Services;

/// <summary>How times read across the app (docs/DESIGN.md "Copy").</summary>
public static class TimeFormats
{
    /// <summary>A shift's hours, e.g. "7:00–15:00".</summary>
    public static string ShiftHours(ShiftDto shift) => $"{shift.Start:H:mm}–{shift.End:H:mm}";
}
