namespace PerTime.Operations;

public enum VisitOutcome { Saved, NotFound, Invalid, Conflict }
public sealed record VisitResult(VisitOutcome Outcome,Guid? Id=null);
public sealed record VisitValue(Guid Id,string? Value);
public sealed record ProductionVisitInput(Guid? Id,Guid? RequestId,Guid ClientId,Guid ServiceId,DateOnly Date,DateOnly? NextDate,string? Note,VisitValue[]? Fields, TimeOnly? VisitTime=null);
public sealed record VisitSnapshot(Guid Id,string Label,string Type,bool Required,string[] Options,string Value);
public sealed record VisitDetails(Guid Id,Guid ClientId,Guid ServiceId,Guid CategoryId,string Service,DateOnly Date,DateOnly BaseDue,DateOnly NextDate,string Note,List<VisitSnapshot> CustomFields,string? RecurrenceUnit=null,int? RecurrenceCount=null,DateTimeOffset? VisitedAtUtc=null,DateTimeOffset? BaseDueAtUtc=null,DateTimeOffset? ProviderDueAtUtc=null);
public sealed record CustomerVisitDetail(Guid Id,string ServiceName,DateOnly VisitedOn,DateOnly BaseDue,DateOnly ProviderDue,List<CustomerVisitValue> CustomFields,string? RecurrenceUnit=null,int? RecurrenceCount=null,DateTimeOffset? VisitedAtUtc=null,DateTimeOffset? BaseDueAtUtc=null,DateTimeOffset? ProviderDueAtUtc=null);
public sealed record CustomerVisitValue(Guid Id,string Label,string Value);

/// <summary>Application boundary for ProviderVisits; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IProviderVisits
{
    Task<List<VisitDetails>?> ProviderHistoryAsync(Guid owner,Guid business,int skip,int take,CancellationToken ct);
    Task<List<CustomerVisitDetail>?> CustomerHistoryAsync(Guid customer,Guid business,int skip,int take,CancellationToken ct);
    Task<VisitResult> SaveAsync(Guid owner,Guid business,ProductionVisitInput input,CancellationToken ct);
}
