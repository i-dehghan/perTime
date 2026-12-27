namespace PerTime.Operations;

/// <summary>Application boundary for AppointmentReminderStore; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IAppointmentReminderStore
{
    Task<AppointmentReminderPreference?> ReadAsync(Guid account,Guid business,Guid booking,CancellationToken ct);
    Task<BookingOutcome> SaveAsync(Guid account,Guid business,Guid booking,AppointmentReminderPreference value,CancellationToken ct);
    Task<int> GenerateAsync(CancellationToken ct);
}
