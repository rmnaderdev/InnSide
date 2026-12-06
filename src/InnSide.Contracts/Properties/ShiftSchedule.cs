namespace InnSide.Contracts.Properties;

/// <summary>The shift that is running, and the date it started on.</summary>
public readonly record struct CurrentShift(ShiftDto Shift, DateOnly ShiftDate);

/// <summary>
/// Works out the current shift from a property's shift definitions. The client and the
/// server share it so they always agree on which shift is running.
/// </summary>
public static class ShiftSchedule
{
    /// <summary>
    /// Finds the shift that contains <paramref name="propertyLocalTime"/>. A shift that runs
    /// past midnight belongs to the date it started, so 2:00 on Dec 5 is the Dec 4 Night shift.
    /// Returns null when the shifts leave the time uncovered.
    /// </summary>
    public static CurrentShift? Find(IEnumerable<ShiftDto> shifts, DateTime propertyLocalTime)
    {
        var time = TimeOnly.FromDateTime(propertyLocalTime);
        var date = DateOnly.FromDateTime(propertyLocalTime);

        foreach (var shift in shifts)
        {
            // IsBetween is start-inclusive, end-exclusive, and handles ranges that wrap past midnight.
            if (!time.IsBetween(shift.Start, shift.End))
            {
                continue;
            }

            var crossedMidnight = shift.End < shift.Start && time < shift.End;
            return new CurrentShift(shift, crossedMidnight ? date.AddDays(-1) : date);
        }

        return null;
    }
}
