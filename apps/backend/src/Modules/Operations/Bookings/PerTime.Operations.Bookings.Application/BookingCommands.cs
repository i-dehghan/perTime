namespace PerTime.Operations;

/// <summary>Ephemeral invalidation is emitted only after the transactional booking adapter
/// reports a committed change. The durable booking and notice rows remain authoritative.</summary>
public interface IBookingChangePublisher
{
    void Publish(BookingChange change);
}

public sealed class BookingCommands(IBookingEngine store,IBookingChangePublisher? publisher=null)
{
    public async Task<BookingResult> CreateAsync(Guid actor,Guid business,Guid service,BookingSlot slot,CancellationToken ct) =>
        Committed(await store.CreateAsync(actor,business,service,slot,ct));

    public async Task<BookingResult> ChangeAsync(Guid actor,bool provider,Guid business,Guid booking,string action,BookingSlot? slot,CancellationToken ct) =>
        Committed(await store.ChangeAsync(actor,provider,business,booking,action,slot,ct));

    private BookingResult Committed(BookingResult result)
    {
        if(result.Outcome==BookingOutcome.Saved&&result.Change is { } change)publisher?.Publish(change);
        return result;
    }
}
