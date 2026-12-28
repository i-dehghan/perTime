namespace PerTime.Operations;

/// <summary>Application boundary for BusinessPhotos; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IBusinessPhotos
{
    Task<bool> IsOwnerAsync(Guid actor,Guid business,CancellationToken ct);
    Task<byte[]?> ReadAsync(Guid actor,Guid business,bool customer,CancellationToken ct);
    Task<bool> RemoveAsync(Guid actor,Guid business,CancellationToken ct);
    Task<bool> SaveAsync(Guid actor,Guid business,byte[] jpeg,CancellationToken ct);
}
