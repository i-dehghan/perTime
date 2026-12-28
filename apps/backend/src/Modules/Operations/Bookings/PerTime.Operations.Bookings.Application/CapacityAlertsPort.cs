namespace PerTime.Operations;

public sealed record CapacityWatchView(Guid Id,Guid BusinessServiceId,string ServiceName,DateOnly Date,TimeOnly Start,TimeOnly End,bool IsActive,DateTimeOffset? FulfilledUtc);

/// <summary>Application boundary for CapacityAlerts; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface ICapacityAlerts
{
    Task<BookingResult> WatchAsync(Guid customer,Guid businessId,Guid service,BookingSlot slot,CancellationToken ct);
    Task<List<CapacityWatchView>?> ListAsync(Guid customer,Guid business,CancellationToken ct);
    Task<BookingOutcome> StopAsync(Guid customer,Guid business,Guid id,CancellationToken ct);
    Task<int> GenerateAsync(CancellationToken ct);
}
