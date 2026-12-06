namespace InnSide.UI.Services;

public enum NavSection
{
    Home,
    Requests,
    Rooms,
    ShiftLog,
    Messages,
}

/// <summary>
/// The count badges on the navigation (docs/DESIGN.md "App shell"). Each feature sets its own:
/// Requests (new for the user's department), Shift log (unacknowledged must-read notes) and
/// Messages (total unread).
/// </summary>
public sealed class NavBadges
{
    private readonly Dictionary<NavSection, int> _counts = [];

    public event Action? Changed;

    public int Get(NavSection section) => _counts.GetValueOrDefault(section);

    public void Set(NavSection section, int count)
    {
        if (Get(section) == count)
        {
            return;
        }

        _counts[section] = count;
        Changed?.Invoke();
    }
}
