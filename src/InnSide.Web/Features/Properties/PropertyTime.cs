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
}
