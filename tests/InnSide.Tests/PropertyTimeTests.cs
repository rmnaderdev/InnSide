using InnSide.Web.Features.Properties;

namespace InnSide.Tests;

/// <summary>"Done today" and "closed today" start at local midnight at the property, not in UTC.</summary>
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
}
