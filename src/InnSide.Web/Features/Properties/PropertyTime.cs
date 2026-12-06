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
        var localMidnight = TimeZoneInfo.ConvertTime(now, timeZone).Date;
        return new DateTimeOffset(localMidnight, timeZone.GetUtcOffset(localMidnight)).ToUniversalTime();
    }

    /// <summary>The property's wall-clock time at <paramref name="instant"/>.</summary>
    public static DateTime ToLocal(DateTimeOffset instant, string timeZoneId) =>
        TimeZoneInfo.ConvertTime(instant, TimeZoneInfo.FindSystemTimeZoneById(timeZoneId)).DateTime;

    /// <summary>A wall-clock time at the property, as a UTC instant.</summary>
    public static DateTimeOffset ToUtc(DateTime local, string timeZoneId)
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        return new DateTimeOffset(unspecified, timeZone.GetUtcOffset(unspecified)).ToUniversalTime();
    }

    /// <summary>
    /// The shift running at <paramref name="instant"/> at the property, and the date it started on:
    /// at 2:00 local time on Dec 5, that's the Night shift of Dec 4. Null if no shift covers it.
    /// </summary>
    public static CurrentShift? ShiftAt(DateTimeOffset instant, string timeZoneId, IEnumerable<ShiftDto> shifts) =>
        ShiftSchedule.Find(shifts, ToLocal(instant, timeZoneId));
}
