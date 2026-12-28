namespace PerTime.Operations.LocalAcceptance;

// The local acceptance adapter uses integer business identifiers and a separate
// verified cookie identity. Its types must never be treated as production IDs.
public sealed record LocalBookingActor(string AccountId, string Mobile, bool LegacyCustomer, bool LegacyProvider);
public sealed record LocalBookingRow(int Id,int BusinessId,string BusinessName,int ServiceId,string Service,string Date,string Start,string End,string Status,string CustomerName);
public sealed record LocalBookingServiceOption(int Id,string Name,int CategoryId,int IntervalDays,int? DurationMinutes);
public sealed record LocalBookingWorkDay(bool Enabled,string Start,string End,bool Second,string Start2,string End2);
public sealed record LocalBookingSchedule(LocalBookingWorkDay[] Days,string[] Holidays,int? SlotMinutes);
public sealed record LocalBookingOptions(IReadOnlyList<LocalBookingServiceOption> Services,LocalBookingSchedule Schedule);
public sealed record LocalBookingInput(int BusinessId,int ServiceId,DateOnly Date,string Start,string End);
public sealed record LocalBookingReschedule(DateOnly Date,string Start,string End);
public sealed record LocalBookingStatus(string? Status);
public sealed record LocalBookingCreated(int Id,string Status);
public sealed record LocalBookingCommitted(string Customer,string? Provider);
public enum LocalBookingOutcome { Ok, NoContent, Forbidden, NotFound, Conflict, Invalid }
public sealed record LocalBookingResult<T>(LocalBookingOutcome Outcome,T? Value=default,LocalBookingCommitted? Change=null);
public readonly record struct LocalBookingUnit;

// A port for the isolated local adapter; the host obtains actor scope from the
// authenticated principal, not a client request body. Only a committed change
// can carry the event hint, preventing a failed or duplicate write from emitting.
public interface ILocalBookingOperations
{
    Task<LocalBookingResult<LocalBookingOptions>> OptionsAsync(LocalBookingActor actor,int id,CancellationToken ct);
    Task<LocalBookingResult<IReadOnlyList<AvailableBookingInterval>>> AvailabilityAsync(LocalBookingActor actor,int id,DateOnly date,int? exclude,bool? slots,int? serviceId,CancellationToken ct);
    Task<LocalBookingResult<IReadOnlyList<LocalBookingRow>>> CustomerBookingsAsync(LocalBookingActor actor,CancellationToken ct);
    Task<LocalBookingResult<LocalBookingCreated>> CreateAsync(LocalBookingActor actor,LocalBookingInput input,CancellationToken ct);
    Task<LocalBookingResult<LocalBookingUnit>> RescheduleAsync(LocalBookingActor actor,int id,LocalBookingReschedule input,CancellationToken ct);
    Task<LocalBookingResult<LocalBookingUnit>> CancelAsync(LocalBookingActor actor,int id,CancellationToken ct);
    Task<LocalBookingResult<IReadOnlyList<LocalBookingRow>>> ProviderBookingsAsync(LocalBookingActor actor,int id,CancellationToken ct);
    Task<LocalBookingResult<LocalBookingUnit>> ChangeStatusAsync(LocalBookingActor actor,int businessId,int id,LocalBookingStatus input,CancellationToken ct);
}

public interface ILocalBookingChangePublisher
{
    void Publish(LocalBookingCommitted change);
}

/// <summary>Local use case orchestration. The transport does not publish domain
/// notifications; the adapter returns a committed change and the use case emits
/// an ephemeral hint only on a successful, non-replayed mutation.</summary>
public sealed class LocalBookingCommands(ILocalBookingOperations store,ILocalBookingChangePublisher publisher)
{
    public async Task<LocalBookingResult<LocalBookingCreated>> CreateAsync(LocalBookingActor actor,LocalBookingInput input,CancellationToken ct) =>
        Committed(await store.CreateAsync(actor,input,ct));
    public async Task<LocalBookingResult<LocalBookingUnit>> RescheduleAsync(LocalBookingActor actor,int id,LocalBookingReschedule input,CancellationToken ct) =>
        Committed(await store.RescheduleAsync(actor,id,input,ct));
    public async Task<LocalBookingResult<LocalBookingUnit>> CancelAsync(LocalBookingActor actor,int id,CancellationToken ct) =>
        Committed(await store.CancelAsync(actor,id,ct));
    public async Task<LocalBookingResult<LocalBookingUnit>> ChangeStatusAsync(LocalBookingActor actor,int businessId,int id,LocalBookingStatus input,CancellationToken ct) =>
        Committed(await store.ChangeStatusAsync(actor,businessId,id,input,ct));
    private LocalBookingResult<T> Committed<T>(LocalBookingResult<T> result)
    {
        if((result.Outcome is LocalBookingOutcome.Ok or LocalBookingOutcome.NoContent)&&result.Change is { } change)publisher.Publish(change);
        return result;
    }
}
