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

    /// <summary>The property's local time now.</summary>
    public DateTime Now => ToPropertyTime(_time.GetUtcNow());

    /// <summary>The shift running now, or null when nobody is signed in.</summary>
    public CurrentShift? CurrentShift =>
        _session.CurrentUser is { } user ? ShiftSchedule.Find(user.Property.Shifts, Now) : null;

    public DateTime ToPropertyTime(DateTimeOffset value) => TimeZoneInfo.ConvertTime(value, TimeZone).DateTime;

    public void Dispose() => _minuteTimer.Dispose();
}
