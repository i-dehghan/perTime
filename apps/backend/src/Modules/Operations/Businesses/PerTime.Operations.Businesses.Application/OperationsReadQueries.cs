namespace PerTime.Operations;

// Read models crossing feature boundaries intentionally contain only the authorized API fields.
public sealed record BusinessView(Guid Id, string Name, Guid? CategoryId, string Province, string City, string Address, int BookingCapacity, string? CategoryName,bool IsSaved,bool HasPhoto,Guid? MainCategoryId,string? MainCategoryName,bool IsMuted,double? Latitude,double? Longitude);
public sealed record CustomerView(Guid Id, string DisplayName, string Mobile);
public sealed record ProviderVisitView(Guid Id, Guid CustomerRelationshipId, string ServiceName, DateOnly VisitedOn, DateOnly ProviderDue, string Note);
public sealed record CustomerVisitView(Guid Id, string ServiceName, DateOnly VisitedOn, DateOnly BaseDue, DateOnly ProviderDue,DateTimeOffset? VisitedAtUtc,DateTimeOffset? BaseDueAtUtc,DateTimeOffset? ProviderDueAtUtc);
public sealed record ProviderBookingView(Guid Id, Guid CustomerRelationshipId, Guid BusinessServiceId, string ServiceName, string CustomerName, DateOnly Date, TimeOnly Start, TimeOnly End, string Status);
public sealed record CustomerRecurringView(Guid BusinessId, Guid VisitId, Guid ServiceId, string ServiceName, DateOnly VisitedOn, DateOnly BaseDue, DateOnly ProviderDue, DateOnly SuggestedDue, DateOnly EffectiveDue, bool RemindersEnabled, int? LeadDays, int Weekdays, DateOnly? CustomerOverride,string? RecurrenceUnit,int? RecurrenceCount,DateTimeOffset? VisitedAtUtc,DateTimeOffset? BaseDueAtUtc,DateTimeOffset? ProviderDueAtUtc,DateTimeOffset? SuggestedDueAtUtc,DateTimeOffset? EffectiveDueAtUtc)
{
    public static CustomerRecurringView From(RecurringObligation r) =>
        new(r.BusinessId, r.VisitId, r.ServiceId, r.ServiceName, r.VisitedOn, r.BaseDue, r.ProviderDue, r.SuggestedDue,
            r.EffectiveDue, r.RemindersEnabled, r.LeadDays, r.Weekdays, r.CustomerOverride,r.RecurrenceUnit,r.RecurrenceCount,r.VisitedAtUtc,r.BaseDueAtUtc,r.ProviderDueAtUtc,r.SuggestedDueAtUtc,r.EffectiveDueAtUtc);
}
public sealed record CustomerBookingView(Guid Id, Guid BusinessServiceId, string ServiceName, DateOnly Date, TimeOnly Start, TimeOnly End, string Status);

/// <summary>Composed, paged operational read models. All visibility and relationship predicates
/// must be applied by the persistence adapter, never inferred from caller-controlled tenant IDs.</summary>
public interface IOperationsReadQueries
{
    Task<bool> IsVisibleAsync(Guid account,Guid businessId,bool customer,CancellationToken ct);
    Task<List<BusinessView>> ProviderBusinessesAsync(Guid account,int skip,int take,CancellationToken ct);
    Task<List<BusinessView>> CustomerBusinessesAsync(Guid account,int skip,int take,CancellationToken ct);
    Task<List<CustomerView>> ProviderCustomersAsync(Guid account,Guid businessId,int skip,int take,CancellationToken ct);
    Task<List<ProviderVisitView>> ProviderVisitsAsync(Guid account,Guid businessId,int skip,int take,CancellationToken ct);
    Task<List<CustomerVisitView>> CustomerVisitsAsync(Guid account,Guid businessId,int skip,int take,CancellationToken ct);
    Task<List<ProviderBookingView>> ProviderBookingsAsync(Guid account,Guid businessId,int skip,int take,CancellationToken ct);
    Task<List<CustomerBookingView>> CustomerBookingsAsync(Guid account,Guid businessId,int skip,int take,CancellationToken ct);
}
