namespace PerTime.Operations;

public sealed record CheckInGrant(string Code, DateTimeOffset ExpiresUtc);
public sealed record CheckInReceipt(Guid Id, Guid CustomerRelationshipId, string DisplayName, DateTimeOffset RedeemedUtc);

/// <summary>Application boundary for CheckInTokens; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface ICheckInTokens
{
    Task<CheckInGrant?> IssueAsync(Guid customer,Guid business,CancellationToken ct);
    Task<CheckInReceipt?> RedeemAsync(Guid provider,Guid business,string? code,CancellationToken ct);
}
