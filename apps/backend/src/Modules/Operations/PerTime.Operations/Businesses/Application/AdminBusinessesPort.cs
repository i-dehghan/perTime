namespace PerTime.Operations;

public sealed record AdminBusinessRecord(Guid Id,string Name,Guid? CategoryId,string CategoryName,string OwnerName,
    string OwnerHint,string Province,string City,string Address,string Status,int ActiveServices);
public sealed record AdminBusinessInput(string? Name,Guid CategoryId,string? OwnerMobile,string? Province,string? City,string? Address);

/// <summary>Application boundary for AdminBusinesses; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IAdminBusinesses
{
    Task<List<AdminBusinessRecord>?> RowsAsync(Guid actor,int skip,int take,CancellationToken ct);
    Task<BusinessResult> SaveAsync(Guid actor,Guid? id,AdminBusinessInput input,CancellationToken ct);
}
