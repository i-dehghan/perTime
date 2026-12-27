namespace PerTime.Operations;

/// <summary>Calendar-day recurrence; no UTC conversion of stored visit dates.
/// A new completed visit supersedes older visits for the same relationship and service.
/// Preferences move only forward from the preserved provider baseline; explicit valid override wins.</summary>
public static class RecurringDue
{
    public static DateOnly Suggest(DateOnly providerDue, int weekdays)
    {
        if (weekdays is < 0 or > 127) throw new ArgumentOutOfRangeException(nameof(weekdays));
        if (weekdays == 0) return providerDue;
        for (var shift = 0; shift < 7 && providerDue.DayNumber <= DateOnly.MaxValue.DayNumber - shift; shift++)
        {
            var day = providerDue.AddDays(shift);
            if ((weekdays & (1 << (int)day.DayOfWeek)) != 0) return day;
        }
        // A date beyond the representable calendar is not a valid new due date.
        return providerDue;
    }

    public static DateOnly Effective(DateOnly visitedOn, DateOnly suggested, DateOnly? customerOverride) =>
        customerOverride is { } date && date > visitedOn ? date : suggested;
}
