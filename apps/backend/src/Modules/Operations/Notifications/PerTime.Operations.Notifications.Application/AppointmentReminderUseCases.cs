namespace PerTime.Operations;

public sealed class AppointmentReminderUseCases(IAppointmentReminderStore store)
{
    public Task<AppointmentReminderPreference?> ReadAsync(Guid account,Guid business,Guid booking,CancellationToken ct)=>store.ReadAsync(account,business,booking,ct);
    public Task<BookingOutcome> SaveAsync(Guid account,Guid business,Guid booking,AppointmentReminderPreference value,CancellationToken ct)=>
        value is {IsValid:true}?store.SaveAsync(account,business,booking,value,ct):Task.FromResult(BookingOutcome.Invalid);
}
