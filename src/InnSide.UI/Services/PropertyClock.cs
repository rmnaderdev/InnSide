using System.Globalization;
using InnSide.Contracts.Properties;

namespace InnSide.UI.Services;

/// <summary>
/// The current time in the signed-in user's property. Times are stored in UTC and always
/// shown in the property's time zone, whatever the device's own zone is.
/// </summary>
public sealed class PropertyClock : IDisposable
{
    private readonly AuthSession _session;
    private readonly TimeProvider _time;
    private readonly ITimer _minuteTimer;
    private string? _timeZoneId;
    private TimeZoneInfo _timeZone = TimeZoneInfo.Local;

    public PropertyClock(AuthSession session, TimeProvider time)
    {
        _session = session;
        _time = time;
        _minuteTimer = time.CreateTimer(_ => MinuteElapsed?.Invoke(), null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
    }

    /// <summary>Raised once a minute, so text that depends on the time (greeting, current shift) stays fresh.</summary>
    public event Action? MinuteElapsed;

    public TimeZoneInfo TimeZone
    {
        get
        {
            var id = _session.CurrentUser?.Property.TimeZoneId;
            if (id != _timeZoneId)
            {
                _timeZoneId = id;
                _timeZone = id is not null && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) ? zone : TimeZoneInfo.Local;
            }

            return _timeZone;
        }
    }

    public DateTimeOffset UtcNow => _time.GetUtcNow();

    /// <summary>The property's local time now.</summary>
    public DateTime Now => ToPropertyTime(UtcNow);

    /// <summary>The shift running now, or null when nobody is signed in.</summary>
    public CurrentShift? CurrentShift =>
        _session.CurrentUser is { } user ? ShiftSchedule.Find(user.Property.Shifts, Now) : null;

    public DateTime ToPropertyTime(DateTimeOffset value) => TimeZoneInfo.ConvertTime(value, TimeZone).DateTime;

    /// <summary>"just now", "N min ago", "N hr ago", then the clock time (docs/DESIGN.md "Copy").</summary>
    public string Ago(DateTimeOffset value)
    {
        // A device clock a little behind the server's makes brand-new things look slightly in the future.
        var elapsed = UtcNow - value;
        if (elapsed < TimeSpan.FromMinutes(1))
        {
            return "just now";
        }

        if (elapsed < TimeSpan.FromHours(1))
        {
            return $"{(int)elapsed.TotalMinutes} min ago";
        }

        return elapsed < TimeSpan.FromHours(12) ? $"{(int)elapsed.TotalHours} hr ago" : ClockTime(value);
    }

    /// <summary>
    /// <see cref="Ago"/> without "ago", for room tiles where space is tight: "just now", "52 min",
    /// "1 hr", then the clock time, or "Yesterday" or the date when it isn't today.
    /// </summary>
    public string ShortAgo(DateTimeOffset value)
    {
        var elapsed = UtcNow - value;
        if (elapsed < TimeSpan.FromMinutes(1))
        {
            return "just now";
        }

        if (elapsed < TimeSpan.FromHours(1))
        {
            return $"{(int)elapsed.TotalMinutes} min";
        }

        if (elapsed < TimeSpan.FromHours(12))
        {
            return $"{(int)elapsed.TotalHours} hr";
        }

        var local = ToPropertyTime(value);
        var today = Now.Date;
        return local.Date == today ? local.ToString("h:mm tt", CultureInfo.InvariantCulture)
            : local.Date == today.AddDays(-1) ? "Yesterday"
            : local.ToString("MMM d", CultureInfo.InvariantCulture);
    }

    /// <summary>The property-local clock time, e.g. "7:40 AM", with the day when it isn't today.</summary>
    public string ClockTime(DateTimeOffset value)
    {
        var local = ToPropertyTime(value);
        var today = Now.Date;
        var time = local.ToString("h:mm tt", CultureInfo.InvariantCulture);

        if (local.Date == today)
        {
            return time;
        }

        return local.Date == today.AddDays(-1)
            ? $"Yesterday, {time}"
            : $"{local.ToString("MMM d", CultureInfo.InvariantCulture)}, {time}";
    }

    public void Dispose() => _minuteTimer.Dispose();
}
