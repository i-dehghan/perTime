namespace PerTime.Operations;

public enum BookingOutcome { Saved, NotFound, Invalid, Conflict }
public sealed record BookingChange(Guid Customer, Guid Provider);
public sealed record BookingResult(BookingOutcome Outcome, Guid? BookingId = null, BookingChange? Change = null);
public sealed record BookingSlot(DateOnly Date, TimeOnly Start, TimeOnly End);
public sealed record BookingServiceOption(Guid Id,string Name,int? DurationMinutes=null);
public sealed record BookingInterval(int Weekday,int Ordinal,TimeOnly Start,TimeOnly End);
public sealed record BookingOptions(int Capacity,List<BookingServiceOption> Services,List<BookingInterval> WorkIntervals,List<DateOnly> Holidays,bool IsMuted,int SlotMinutes);

/// <summary>Application boundary for BookingEngine; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IBookingEngine
{
    Task<BookingOptions?> OptionsAsync(Guid account, Guid businessId, CancellationToken ct);
    Task<IReadOnlyList<AvailableBookingInterval>?> AvailabilityAsync(Guid account,Guid businessId,DateOnly date,Guid? exclude,CancellationToken ct,bool slots=false,Guid? serviceId=null);
    Task<BookingResult> CreateAsync(Guid account,Guid businessId,Guid service,BookingSlot slot,CancellationToken ct);
    Task<BookingResult> ChangeAsync(Guid actor,bool provider,Guid businessId,Guid bookingId,string action,BookingSlot? slot,CancellationToken ct);
    Task<BookingOutcome> SetCapacityAsync(Guid owner,Guid businessId,int capacity,CancellationToken ct);
}
