using System.Globalization;

namespace PerTime.Operations;

/// <summary>Recurrence is independent from appointment duration. Hour means elapsed
/// hours; day means a Tehran calendar day; month/year use the Persian calendar.
/// All historic visit rules are snapshotted, not inferred from a changed service.</summary>
public sealed record ServiceRecurrence
{
    public const string Day = "day";
    public const string Hour = "hour";
    public const string Month = "month";
    public const string Year = "year";
    private static readonly TimeZoneInfo Tehran = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");

    private ServiceRecurrence(int count, string unit) { Count = count; Unit = unit; }
    public int Count { get; }
    public string Unit { get; }
    public static ServiceRecurrence? Create(int count, string? unit = null)
    {
        unit ??= Day;
        var maximum = unit switch { Hour or Day => 3650, Month => 120, Year => 10, _ => 0 };
        return count >= 1 && count <= maximum ? new(count, unit) : null;
    }
    public static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Tehran).DateTime);

    public static DateTimeOffset? LocalInstant(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        if (Tehran.IsInvalidTime(local) || Tehran.IsAmbiguousTime(local)) return null;
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, Tehran));
    }

    public static TimeOnly LocalTime(DateTimeOffset instant) => TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, Tehran).DateTime);
    public static DateTimeOffset? MoveToDate(DateTimeOffset instant, DateOnly target) =>
        Today(instant) == target ? instant : LocalInstant(target, LocalTime(instant));

    public RecurrenceOccurrence? Calculate(DateOnly visited, TimeOnly? visitTime, DateOnly? providerOverride, DateTimeOffset now)
    {
        if (visited.Year < 2000 || visited > Today(now) ||
            providerOverride is { } manual && (manual <= visited || manual.Year > 2100)) return null;
        try
        {
            if (Unit == Hour)
            {
                if (visitTime is not { } time || time.Ticks % TimeSpan.TicksPerMinute != 0 ||
                    LocalInstant(visited, time) is not { } instant || instant > now) return null;
                var baseline = instant.AddHours(Count);
                var baseDate = Today(baseline);
                var providerTime = providerOverride is { } chosen ? MoveToDate(baseline, chosen) : baseline;
                if (baseDate.Year > 2100 || providerTime is null || providerTime <= instant) return null;
                return new(baseDate, Today(providerTime.Value), instant, baseline, providerTime);
            }
            if (visitTime is not null) return null;
            var calendar = new PersianCalendar();
            var baseDue = Unit switch {
                Day => visited.AddDays(Count),
                Month => DateOnly.FromDateTime(calendar.AddMonths(visited.ToDateTime(TimeOnly.MinValue), Count)),
                Year => DateOnly.FromDateTime(calendar.AddYears(visited.ToDateTime(TimeOnly.MinValue), Count)),
                _ => throw new InvalidOperationException("Invalid recurrence unit.")
            };
            return baseDue.Year > 2100 ? null : new(baseDue, providerOverride ?? baseDue);
        }
        catch (ArgumentOutOfRangeException) { return null; }
    }
}

public sealed record RecurrenceOccurrence(DateOnly BaseDue, DateOnly ProviderDue,
    DateTimeOffset? VisitedAtUtc = null, DateTimeOffset? BaseDueAtUtc = null, DateTimeOffset? ProviderDueAtUtc = null);
