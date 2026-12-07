using System.Globalization;
using InnSide.Web.Features.Properties;

namespace InnSide.Tests;

/// <summary>Days and shifts follow the property's local time, not UTC.</summary>
public sealed class PropertyTimeTests
{
    private const string NewYork = "America/New_York";

    [Fact]
    public void Late_evening_in_New_York_is_still_that_local_day_even_after_UTC_midnight()
    {
        // 03:30 UTC on Dec 5 is 22:30 on Dec 4 in New York (EST, UTC-5).
        var start = PropertyTime.StartOfDay(new DateTimeOffset(2026, 12, 5, 3, 30, 0, TimeSpan.Zero), NewYork);

        Assert.Equal(new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.FromHours(-5)), start);
        Assert.Equal(TimeSpan.Zero, start.Offset);
    }

    [Fact]
    public void Summer_days_start_at_midnight_daylight_time()
    {
        var start = PropertyTime.StartOfDay(new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.Zero), NewYork);

        Assert.Equal(new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.FromHours(-4)), start);
    }

    /// <summary>
    /// The server files notes under the shift running at the property. The UTC date often differs
    /// from the local one, and a Night shift past local midnight keeps the date it started on.
    /// </summary>
    [Theory]
    [InlineData("2026-12-05T04:30:00Z", "Night", "2026-12-04")] // 23:30 Dec 4 EST, though already Dec 5 in UTC
    [InlineData("2026-12-05T07:30:00Z", "Night", "2026-12-04")] // 2:30 Dec 5 EST: past local midnight
    [InlineData("2026-12-05T11:59:00Z", "Night", "2026-12-04")] // 6:59 EST
    [InlineData("2026-12-05T12:00:00Z", "Day", "2026-12-05")] //   7:00 EST
    [InlineData("2026-07-01T11:00:00Z", "Day", "2026-07-01")] //   7:00 EDT: summer is an hour earlier in UTC
    [InlineData("2026-03-08T07:30:00Z", "Night", "2026-03-07")] // 3:30 EDT, the night the clocks skip 2:00
    public void Current_shift_uses_the_propertys_local_time(string utcNow, string expectedShift, string expectedDate)
    {
        var current = PropertyTime.CurrentShift(
            DateTimeOffset.Parse(utcNow, CultureInfo.InvariantCulture), NewYork, ShiftScheduleTests.DemoShifts);

        Assert.NotNull(current);
        Assert.Equal(expectedShift, current.Value.Shift.Name);
        Assert.Equal(DateOnly.Parse(expectedDate, CultureInfo.InvariantCulture), current.Value.ShiftDate);
    }
}
