namespace PerTime.Operations;

/// <summary>Separate QR purposes at the application boundary; authorization and
/// one-time redemption are still decided by the locked persistence adapter.</summary>
public sealed class RelationshipQrUseCases(ICheckInTokens checkIn,IMembershipInvitationTokens invitations)
{
    public Task<CheckInGrant?> IssueCheckInAsync(Guid customer,Guid business,CancellationToken ct)=>
        checkIn.IssueAsync(customer,business,ct);
    public Task<CheckInReceipt?> RedeemCheckInAsync(Guid provider,Guid business,string? code,CancellationToken ct)=>
        CheckInCode.Valid(code)?checkIn.RedeemAsync(provider,business,code,ct):Task.FromResult<CheckInReceipt?>(null);
    public Task<MembershipInviteGrant?> IssueInvitationAsync(Guid provider,Guid business,CancellationToken ct)=>
        invitations.IssueAsync(provider,business,ct);
    public Task<ConsentResult> RedeemInvitationAsync(Guid customer,string? code,CancellationToken ct)=>
        MembershipInviteCode.Valid(code)?invitations.RedeemAsync(customer,code,ct):Task.FromResult(new ConsentResult(ConsentOutcome.NotFound));
}
