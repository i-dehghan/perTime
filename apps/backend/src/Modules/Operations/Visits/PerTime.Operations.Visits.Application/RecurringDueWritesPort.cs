namespace PerTime.Operations;

public sealed record DuePreferences(int Weekdays, bool Enabled, int? LeadDays, bool SmsEnabled=false);
public enum DueWriteResult { Saved, NotFound, Invalid }

/// <summary>Application boundary for RecurringDueWrites; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IRecurringDueWrites
{
    Task<DuePreferences?> PreferencesAsync(Guid account, Guid business, CancellationToken ct);
    Task<DueWriteResult> SavePreferencesAsync(Guid account, Guid business, int weekdays, bool enabled, int leadDays, CancellationToken ct,bool? smsEnabled=null);
    Task<DueWriteResult> SetReminderEnabledAsync(Guid account,Guid business,bool enabled,CancellationToken ct);
    Task<DueWriteResult> SaveOverrideAsync(Guid account, Guid business, Guid visit, DateOnly? date, CancellationToken ct);
}
