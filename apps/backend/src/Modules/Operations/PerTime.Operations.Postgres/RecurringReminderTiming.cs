using System.Globalization;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

/// <summary>One deduplicated reminder per current recurrence occurrence. Calendar-day
/// reminders preserve their legacy source keys; hourly occurrences bind exact UTC minutes.</summary>
public static class RecurringReminderTiming
{
    public static bool IsDue(RecurringObligation due, DateTimeOffset now)
    {
        if (!due.RemindersEnabled || due.LeadDays is not { } lead) return false;
        if (due.EffectiveDueAtUtc is { } at)
        {
            var start = ServiceRecurrence.MoveToDate(at, due.EffectiveDue.AddDays(-lead)) ?? at.AddDays(-lead);
            return start <= now && now <= at;
        }
        var today = ServiceRecurrence.Today(now);
        return due.EffectiveDue >= today && due.EffectiveDue.DayNumber-today.DayNumber <= lead;
    }

    public static string SourceKey(RecurringObligation due) =>
        "recurring:" + due.VisitId.ToString("N") + ":" + (due.EffectiveDueAtUtc is { } at
            ? at.UtcDateTime.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture)
            : due.EffectiveDue.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    public static bool TryReadVisit(string sourceKey, out Guid visitId)
    {
        visitId=default;
        var parts=sourceKey.Split(':');
        return parts.Length==3&&parts[0]=="recurring"&&Guid.TryParseExact(parts[1],"N",out visitId);
    }
}
