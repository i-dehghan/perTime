namespace PerTime.Operations;

public sealed record RecurringObligation(Guid VisitId, Guid BusinessId, Guid RelationshipId,
    Guid ServiceId, string ServiceName, DateOnly VisitedOn, DateOnly BaseDue, DateOnly ProviderDue,
    DateOnly SuggestedDue, DateOnly EffectiveDue, bool RemindersEnabled, int? LeadDays, int Weekdays,
    DateOnly? CustomerOverride,string? RecurrenceUnit=null,int? RecurrenceCount=null,
    DateTimeOffset? VisitedAtUtc=null,DateTimeOffset? BaseDueAtUtc=null,DateTimeOffset? ProviderDueAtUtc=null,
    DateTimeOffset? SuggestedDueAtUtc=null,DateTimeOffset? EffectiveDueAtUtc=null);

/// <summary>Application boundary for RecurringDueQueries; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IRecurringDueQueries
{
    Task<List<RecurringObligation>> ForCustomer(Guid accountId, int skip, int take, CancellationToken ct);
    Task<List<RecurringObligation>> ForCustomer(Guid accountId, Guid businessId, int skip, int take, CancellationToken ct);
    Task<List<RecurringObligation>> ForProvider(Guid accountId, Guid businessId, int skip, int take, CancellationToken ct);
}
