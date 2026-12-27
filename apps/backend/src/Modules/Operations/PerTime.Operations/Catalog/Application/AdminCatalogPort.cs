namespace PerTime.Operations;

public enum CatalogOutcome { Saved, NotFound, Invalid, Conflict }
public sealed record CatalogResult(CatalogOutcome Outcome,Guid? Id=null);
public sealed record CatalogCategory(Guid Id,string Name,Guid? ParentId,int? DefaultIntervalDays);
public sealed record CatalogField(Guid Id,Guid CategoryId,string Label,string Type,bool Required,string[] Options,int Version);
public sealed record FieldInput(Guid CategoryId,string Label,string Type,bool Required,string[] Options);

/// <summary>Application boundary for AdminCatalog; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IAdminCatalog
{
    Task<List<CatalogCategory>> CategoriesAsync(CancellationToken ct);
    Task<List<CatalogField>> FieldsAsync(Guid? category,CancellationToken ct);
    Task<CatalogResult> SaveCategoryAsync(Guid admin,Guid? id,string? name,CancellationToken ct,Guid? parentId=null,int? defaultIntervalDays=null,bool updateDetails=false);
    Task<CatalogResult> SaveFieldAsync(Guid admin,Guid? id,FieldInput input,CancellationToken ct);
    Task<CatalogResult> UpdateServiceAsync(Guid admin,Guid id,string? name,int intervalDays,CancellationToken ct,string? recurrenceUnit=null);
    Task<int?> DefaultLeadDaysAsync(CancellationToken ct);
    Task<CatalogOutcome> SaveDefaultLeadDaysAsync(Guid admin,int days,CancellationToken ct);
}
