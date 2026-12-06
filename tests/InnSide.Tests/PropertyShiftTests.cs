using InnSide.Contracts.Properties;
using InnSide.Web.Features.Properties;

namespace InnSide.Tests;

/// <summary>
/// Which shift (and shift date) a moment belongs to at a property, from UTC and the property's
/// time zone. A Night shift that runs past midnight belongs to the date it started (Phase 4).
/// </summary>
public sealed class PropertyShiftTests
{
    private const string NewYork = "America/New_York";

    private static readonly ShiftDto[] DemoShifts =
    [
        new("Day", new TimeOnly(7, 0), new TimeOnly(15, 0)),
        new("Swing", new TimeOnly(15, 0), new TimeOnly(23, 0)),
        new("Night", new TimeOnly(23, 0), new TimeOnly(7, 0)),
    ];

    [Theory]
    // EST is UTC-5 in December.
    [InlineData("2026-12-04T21:30:00Z", "Swing", "2026-12-04")] // 16:30 Dec 4
    [InlineData("2026-12-05T03:59:00Z", "Swing", "2026-12-04")] // 22:59 Dec 4
    [InlineData("2026-12-05T04:00:00Z", "Night", "2026-12-04")] // 23:00 Dec 4
    [InlineData("2026-12-05T05:00:00Z", "Night", "2026-12-04")] // midnight: Dec 5 locally, still Dec 4's Night
    [InlineData("2026-12-05T07:14:00Z", "Night", "2026-12-04")] // 2:14 Dec 5, the must-read note
    [InlineData("2026-12-05T11:59:00Z", "Night", "2026-12-04")] // 6:59 Dec 5
    [InlineData("2026-12-05T12:00:00Z", "Day", "2026-12-05")]   // 7:00 Dec 5
    public void Finds_the_shift_from_UTC_in_the_property_time_zone(string utc, string expectedShift, string expectedDate)
    {
        var current = PropertyTime.ShiftAt(DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture), NewYork, DemoShifts);

        Assert.NotNull(current);
        Assert.Equal(expectedShift, current.Value.Shift.Name);
        Assert.Equal(DateOnly.Parse(expectedDate, System.Globalization.CultureInfo.InvariantCulture), current.Value.ShiftDate);
    }

    [Fact]
    public void A_night_shift_across_midnight_into_a_new_month_belongs_to_the_last_day_of_the_old_one()
    {
        // 1:30 on Jan 1, 2027 in New York.
        var current = PropertyTime.ShiftAt(new DateTimeOffset(2027, 1, 1, 6, 30, 0, TimeSpan.Zero), NewYork, DemoShifts);

        Assert.Equal(("Night", new DateOnly(2026, 12, 31)), (current?.Shift.Name, current?.ShiftDate));
    }

    [Fact]
    public void The_night_the_clocks_go_back_is_still_one_night()
    {
        // Nov 1, 2026: clocks go from 2:00 EDT back to 1:00 EST. Both 1:30s belong to Oct 31's Night.
        var firstOneThirty = PropertyTime.ShiftAt(new DateTimeOffset(2026, 11, 1, 5, 30, 0, TimeSpan.Zero), NewYork, DemoShifts);
        var secondOneThirty = PropertyTime.ShiftAt(new DateTimeOffset(2026, 11, 1, 6, 30, 0, TimeSpan.Zero), NewYork, DemoShifts);

        Assert.Equal(new DateOnly(2026, 10, 31), firstOneThirty?.ShiftDate);
        Assert.Equal(new DateOnly(2026, 10, 31), secondOneThirty?.ShiftDate);
    }

    [Fact]
    public void Local_times_convert_back_to_UTC()
    {
        var utc = PropertyTime.ToUtc(new DateTime(2026, 12, 5, 2, 14, 0), NewYork);

        Assert.Equal(new DateTimeOffset(2026, 12, 5, 7, 14, 0, TimeSpan.Zero), utc);
        Assert.Equal(TimeSpan.Zero, utc.Offset);
    }
}
