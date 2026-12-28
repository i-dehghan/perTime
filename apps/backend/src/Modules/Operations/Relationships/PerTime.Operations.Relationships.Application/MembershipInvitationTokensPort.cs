namespace PerTime.Operations;

public sealed record MembershipInviteGrant(string Code, DateTimeOffset ExpiresUtc);

/// <summary>Application boundary for MembershipInvitationTokens; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IMembershipInvitationTokens
{
    Task<MembershipInviteGrant?> IssueAsync(Guid provider,Guid business,CancellationToken ct);
    Task<ConsentResult> RedeemAsync(Guid customer,string? code,CancellationToken ct);
}
