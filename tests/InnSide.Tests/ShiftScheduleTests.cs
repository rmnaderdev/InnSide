using System.Globalization;
using InnSide.Contracts.Properties;

namespace InnSide.Tests;

public sealed class ShiftScheduleTests
{
    /// <summary>The demo hotel's shifts. <see cref="PropertyTimeTests"/> uses them too.</summary>
    internal static readonly ShiftDto[] DemoShifts =
    [
        new("Day", new TimeOnly(7, 0), new TimeOnly(15, 0)),
        new("Swing", new TimeOnly(15, 0), new TimeOnly(23, 0)),
        new("Night", new TimeOnly(23, 0), new TimeOnly(7, 0)),
    ];

    [Theory]
    [InlineData("2026-12-05 07:00", "Day", "2026-12-05")]
    [InlineData("2026-12-05 14:59", "Day", "2026-12-05")]
    [InlineData("2026-12-05 15:00", "Swing", "2026-12-05")]
    [InlineData("2026-12-05 22:59", "Swing", "2026-12-05")]
    [InlineData("2026-12-05 23:00", "Night", "2026-12-05")]
    [InlineData("2026-12-06 00:00", "Night", "2026-12-05")]
    [InlineData("2026-12-06 06:59", "Night", "2026-12-05")]
    [InlineData("2026-12-06 07:00", "Day", "2026-12-06")]
    public void Finds_the_shift_and_the_date_it_started(string propertyLocalTime, string expectedShift, string expectedDate)
    {
        var current = ShiftSchedule.Find(DemoShifts, DateTime.Parse(propertyLocalTime, CultureInfo.InvariantCulture));

        Assert.NotNull(current);
        Assert.Equal(expectedShift, current.Value.Shift.Name);
        Assert.Equal(DateOnly.Parse(expectedDate, CultureInfo.InvariantCulture), current.Value.ShiftDate);
    }

    [Fact]
    public void Returns_null_when_no_shift_covers_the_time()
    {
        ShiftDto[] dayOnly = [DemoShifts[0]];

        Assert.Null(ShiftSchedule.Find(dayOnly, new DateTime(2026, 12, 5, 20, 0, 0)));
    }
}
