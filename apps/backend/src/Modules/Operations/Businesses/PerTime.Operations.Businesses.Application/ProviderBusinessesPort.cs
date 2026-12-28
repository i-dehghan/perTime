namespace PerTime.Operations;

public enum BusinessOutcome { Saved, NotFound, Invalid, Conflict }
public sealed record BusinessResult(BusinessOutcome Outcome,Guid? Id=null,string? Reason=null);
public sealed record ProfileInput(Guid? Id,Guid? RequestId,string FirstName,string LastName,string Name,string Province,string City,string Address,double? Latitude,double? Longitude);
public sealed record BusinessProfile(Guid Id,string FirstName,string LastName,string Name,string Province,string City,string Address,double? Latitude,double? Longitude,Guid? CategoryId,bool HasPhoto);
public sealed record ProviderServiceView(Guid Id,Guid CategoryId,string Name,int IntervalDays,int? DurationMinutes=null,string RecurrenceUnit=ServiceRecurrence.Day);
public sealed record ProviderServiceManagementView(Guid Id,Guid CategoryId,string Name,int IntervalDays,bool IsActive,int? DurationMinutes=null,string RecurrenceUnit=ServiceRecurrence.Day);
public sealed record ProviderServiceFieldView(Guid Id,Guid ServiceId,Guid CategoryId,string Label,string Type,bool Required,string[] Options,bool IsActive,bool IsShadowed=false);
public sealed record ProviderServiceFieldInput(string? Label,string? Type,string[]? Options);

/// <summary>Application boundary for ProviderBusinesses; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IProviderBusinesses
{
    Task<BusinessProfile?> ProfileAsync(Guid owner,Guid id,CancellationToken ct);
    Task<BusinessResult> SaveProfileAsync(Guid owner,ProfileInput input,CancellationToken ct);
    Task<BusinessOutcome> CategoryAsync(Guid owner,Guid business,Guid category,CancellationToken ct);
    Task<List<ProviderServiceView>?> ServicesAsync(Guid owner,Guid business,CancellationToken ct);
    Task<List<ProviderServiceManagementView>?> ServiceCatalogAsync(Guid owner,Guid business,CancellationToken ct);
    Task<BusinessResult> SetServiceActiveAsync(Guid owner,Guid business,Guid serviceId,bool active,CancellationToken ct);
    Task<BusinessResult> AddServiceAsync(Guid owner,Guid business,Guid category,string name,int? intervalDays,CancellationToken ct,int? durationMinutes=null,string? recurrenceUnit=null);
    Task<BusinessResult> EditServiceAsync(Guid owner,Guid business,Guid serviceId,string? name,int intervalDays,CancellationToken ct,int? durationMinutes=null,string? recurrenceUnit=null);
    Task<List<ProviderServiceFieldView>?> ServiceFieldsAsync(Guid owner,Guid business,Guid serviceId,CancellationToken ct);
    Task<List<ProviderServiceFieldView>?> ActiveVisitFieldsAsync(Guid owner,Guid business,CancellationToken ct);
    Task<BusinessResult> AddFieldAsync(Guid owner,Guid business,Guid serviceId,ProviderServiceFieldInput input,CancellationToken ct);
    Task<BusinessResult> SetFieldActiveAsync(Guid owner,Guid business,Guid serviceId,Guid fieldId,bool active,CancellationToken ct);
}
