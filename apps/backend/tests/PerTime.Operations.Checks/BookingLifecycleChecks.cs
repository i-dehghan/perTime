using PerTime.Operations;
using PerTime.Operations.LocalAcceptance;

internal static class BookingLifecycleChecks
{
    public static void Run()
    {
        // Exhaust the supported role/action/status combinations and enforce the
        // distinction between a state transition and an idempotent replay.
        foreach(var current in new[]{"pending","accepted","rejected","cancelled"})
        foreach(var provider in new[]{false,true})
        foreach(var command in new[]{"accepted","rejected","cancelled","rescheduled","unknown"})
        foreach(var slot in new[]{false,true})
        {
            var actual=BookingLifecycle.Evaluate(current,provider,command,slot);
            var permitted=provider?command is "accepted" or "rejected" or "cancelled":command=="cancelled"||command=="rescheduled"&&slot;
            var expected=!permitted?BookingTransitionOutcome.Invalid:current==command?BookingTransitionOutcome.Unchanged:
                current is "rejected" or "cancelled" ||provider&&command!="cancelled"&&current!="pending"?BookingTransitionOutcome.Conflict:BookingTransitionOutcome.Change;
            var next=expected==BookingTransitionOutcome.Change?(command=="rescheduled"?"pending":command):expected==BookingTransitionOutcome.Unchanged?current:null;
            if(actual.Outcome!=expected||actual.NextStatus!=next||actual.RequiresAvailability!=(expected==BookingTransitionOutcome.Change&&command is "accepted" or "rescheduled"))
                throw new InvalidOperationException($"Booking transition mismatch: {current}, provider={provider}, {command}, slot={slot}.");
        }
        Console.WriteLine("80 booking state/role/action/slot combinations passed; duplicates do not require new capacity or a second event.");
    }
}

internal static class LocalBookingCommandChecks
{
    public static async Task RunAsync()
    {
        var actor=new LocalBookingActor("test-customer","",false,false);
        var store=new FakeStore();var publisher=new FakePublisher();
        var commands=new LocalBookingCommands(store,publisher);
        var change=new LocalBookingCommitted(actor.AccountId,"test-provider");
        store.Next=new(LocalBookingOutcome.NoContent,Change:change);
        await commands.CancelAsync(actor,42,default);
        if(publisher.Changes.Count!=1||publisher.Changes[0]!=change||store.Actor!=actor||store.Id!=42)
            throw new InvalidOperationException("Local booking committed event or authenticated scope lost.");
        // Idempotent replay has no change, and failed transactions must never emit a hint.
        store.Next=new(LocalBookingOutcome.NoContent);
        await commands.CancelAsync(actor,42,default);
        store.Next=new(LocalBookingOutcome.Conflict,Change:change);
        await commands.CancelAsync(actor,42,default);
        if(publisher.Changes.Count!=1)throw new InvalidOperationException("A replay or conflict published a booking hint.");
        Console.WriteLine("Local application command forwards authenticated scope and emits exactly one successful committed change.");
    }

    private sealed class FakePublisher:ILocalBookingChangePublisher
    {
        public List<LocalBookingCommitted> Changes { get; }=[];
        public void Publish(LocalBookingCommitted change)=>Changes.Add(change);
    }
    private sealed class FakeStore:ILocalBookingOperations
    {
        public LocalBookingResult<LocalBookingUnit> Next { get;set; }=new(LocalBookingOutcome.Conflict);
        public LocalBookingActor? Actor { get;private set; }
        public int Id { get;private set; }
        public Task<LocalBookingResult<LocalBookingUnit>> CancelAsync(LocalBookingActor actor,int id,CancellationToken ct)
        { Actor=actor;Id=id;return Task.FromResult(Next); }
        public Task<LocalBookingResult<LocalBookingOptions>> OptionsAsync(LocalBookingActor actor,int id,CancellationToken ct)=>throw new NotSupportedException();
        public Task<LocalBookingResult<IReadOnlyList<AvailableBookingInterval>>> AvailabilityAsync(LocalBookingActor actor,int id,DateOnly date,int? exclude,bool? slots,int? serviceId,CancellationToken ct)=>throw new NotSupportedException();
        public Task<LocalBookingResult<IReadOnlyList<LocalBookingRow>>> CustomerBookingsAsync(LocalBookingActor actor,CancellationToken ct)=>throw new NotSupportedException();
        public Task<LocalBookingResult<LocalBookingCreated>> CreateAsync(LocalBookingActor actor,LocalBookingInput input,CancellationToken ct)=>throw new NotSupportedException();
        public Task<LocalBookingResult<LocalBookingUnit>> RescheduleAsync(LocalBookingActor actor,int id,LocalBookingReschedule input,CancellationToken ct)=>throw new NotSupportedException();
        public Task<LocalBookingResult<IReadOnlyList<LocalBookingRow>>> ProviderBookingsAsync(LocalBookingActor actor,int id,CancellationToken ct)=>throw new NotSupportedException();
        public Task<LocalBookingResult<LocalBookingUnit>> ChangeStatusAsync(LocalBookingActor actor,int businessId,int id,LocalBookingStatus input,CancellationToken ct)=>throw new NotSupportedException();
    }
}
