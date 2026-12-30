namespace PerTime.Operations;

/// <summary>Validate the input before persistence; the adapter independently confirms
/// ownership and future reservation coverage under the business lock.</summary>
public sealed class ScheduleUseCases(IBusinessSchedule store)
{
    public Task<WorkSchedule?> ReadAsync(Guid actor,Guid business,CancellationToken ct) =>
        store.ReadAsync(actor,business,ct);

    public Task<BookingOutcome> SaveAsync(Guid actor,Guid business,WorkSchedule input,CancellationToken ct) =>
        WorkScheduleRules.Normalize(input,out _) &&
        (input.SlotMinutes is not int minutes || BookingAvailability.ValidDuration(minutes))
            ?store.SaveAsync(actor,business,input,ct):Task.FromResult(BookingOutcome.Invalid);
}
