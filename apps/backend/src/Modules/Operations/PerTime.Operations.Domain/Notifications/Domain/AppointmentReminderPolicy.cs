using System.Globalization;

namespace PerTime.Operations;

/// <summary>A booking's reminder lead is independent of recurrence and service duration.
/// Appointment times are Tehran local wall-clock times; delivery is compared in UTC.</summary>
public sealed record AppointmentReminderPreference(bool Enabled, int Amount, string Unit, bool SmsEnabled, bool PushEnabled)
{
    public static AppointmentReminderPreference Disabled { get; } = new(false,3,"days",false,false);
    public bool IsValid => (Unit=="hours" && Amount is >=1 and <=720 || Unit=="days" && Amount is >=1 and <=30) &&
        (Enabled || !SmsEnabled && !PushEnabled);
}

public static class AppointmentReminderPolicy
{
    private static TimeZoneInfo Tehran=>TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");
    public static DateTimeOffset? AppointmentUtc(DateOnly date,TimeOnly start) => ToUtc(date.ToDateTime(start));
    private static DateTimeOffset? ToUtc(DateTime local)
    {
        if(Tehran.IsInvalidTime(local)||Tehran.IsAmbiguousTime(local))return null;
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local,Tehran),TimeSpan.Zero);
    }
    public static DateTimeOffset? DueUtc(DateOnly date,TimeOnly start,AppointmentReminderPreference pref)
    {
        if(!pref.IsValid || date.Year is <2000 or >2100)return null;
        var local=date.ToDateTime(start);
        return ToUtc(pref.Unit=="days"?local.AddDays(-pref.Amount):local.AddHours(-pref.Amount));
    }
    public static bool IsDue(DateOnly date,TimeOnly start,AppointmentReminderPreference pref,DateTimeOffset now) =>
        pref.Enabled && DueUtc(date,start,pref) is {} due && AppointmentUtc(date,start) is {} appointment && now>=due&&now<appointment;
    // The booked time is the identity of the reminder; changing the lead does not create duplicates.
    public static string SourceKey(Guid booking,DateOnly date,TimeOnly start) =>
        $"appointment:{booking:N}:{date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)}:{start.ToString("HHmm",CultureInfo.InvariantCulture)}";
    public static bool TrySource(string source,out Guid booking,out DateOnly date,out TimeOnly start)
    {
        booking=default;date=default;start=default;
        var parts=source.Split(':');
        return parts.Length==4&&parts[0]=="appointment"&&Guid.TryParseExact(parts[1],"N",out booking)&&
            DateOnly.TryParseExact(parts[2],"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date)&&
            TimeOnly.TryParseExact(parts[3],"HHmm",CultureInfo.InvariantCulture,DateTimeStyles.None,out start);
    }
    public static string Message(DateOnly date,TimeOnly start)
    {
        var calendar=new PersianCalendar();var local=date.ToDateTime(start);
        return $"یادآوری نوبت پرتایم: {calendar.GetYear(local):0000}/{calendar.GetMonth(local):00}/{calendar.GetDayOfMonth(local):00} ساعت {start.ToString("HH:mm",CultureInfo.InvariantCulture)}";
    }
}
