namespace PerTime.Operations;

/// <summary>Application boundary for CustomerAccounts; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface ICustomerAccounts
{
    Task<Guid> RegisterVerifiedAsync(string canonicalMobile,string displayName,CancellationToken ct);
    Task<Guid> RegisterProviderVerifiedAsync(string canonicalMobile,string displayName,CancellationToken ct);
}
