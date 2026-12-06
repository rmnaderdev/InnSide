using InnSide.Contracts.Properties;

namespace InnSide.Web.Features.Properties;

/// <summary>Converts between UTC (how times are stored) and a property's local time.</summary>
public static class PropertyTime
{
    /// <summary>
    /// Local midnight at the property on the day that contains <paramref name="now"/>, as a UTC
    /// value (Npgsql only writes UTC to <c>timestamp with time zone</c>).
    /// </summary>
    public static DateTimeOffset StartOfDay(DateTimeOffset now, string timeZoneId)
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        return ToUtc(TimeZoneInfo.ConvertTime(now, timeZone).Date, timeZoneId);
    }

    /// <summary>
    /// A property-local date and time as UTC (Npgsql only writes UTC to <c>timestamp with time
    /// zone</c>). Used for "midnight here" and for seeding times like "2:14 AM last night".
    /// </summary>
    public static DateTimeOffset ToUtc(DateTime propertyLocalTime, string timeZoneId)
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        return new DateTimeOffset(propertyLocalTime, timeZone.GetUtcOffset(propertyLocalTime)).ToUniversalTime();
    }

    /// <summary>
    /// The shift running at the property at <paramref name="now"/>, and the date it started on
    /// (a Night shift belongs to the date it started). Null when the shifts leave the time uncovered.
    /// </summary>
    public static CurrentShift? CurrentShift(DateTimeOffset now, string timeZoneId, IEnumerable<ShiftDto> shifts)
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        return ShiftSchedule.Find(shifts, TimeZoneInfo.ConvertTime(now, timeZone).DateTime);
    }
}
