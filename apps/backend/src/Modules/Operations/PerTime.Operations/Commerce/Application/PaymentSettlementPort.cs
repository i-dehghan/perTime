namespace PerTime.Operations;

public enum PaymentOutcome { Saved, NotFound, Invalid, Conflict, Unverified }
public sealed record PaymentResult(PaymentOutcome Outcome,Guid? Id=null);
public sealed record PaymentIntentView(Guid Id,string Purpose,string Gateway,string AmountRial,string State,DateTimeOffset CreatedUtc,DateTimeOffset? SettledUtc,DateTimeOffset? FailedUtc);
public sealed record PaymentVerification(string Gateway,string Authority,string Reference,long AmountRial,string Currency);
/// <summary>Implemented by a separately configured trusted payment provider. Only a
/// server-to-server verification result is accepted; browser redirect data is never proof.</summary>
public interface IPaymentVerifier
{
    Task<PaymentVerification?> VerifyAsync(string authority,CancellationToken ct);
}

/// <summary>Application boundary for PaymentSettlement; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IPaymentSettlement
{
    Task<PaymentResult> CreateWalletIntentAsync(Guid owner,Guid business,Guid request,string gateway,long approvedAmountRial,CancellationToken ct);
    Task<PaymentResult> CreateSubscriptionIntentAsync(Guid owner,Guid business,Guid request,string gateway,Guid planId,CancellationToken ct);
    Task<PaymentOutcome> BindGatewayAuthorityAsync(Guid owner,Guid intentId,string authority,CancellationToken ct);
    Task<PaymentOutcome> VerifyAndSettleAsync(Guid intentId,IPaymentVerifier trustedVerifier,CancellationToken ct);
    Task<List<PaymentIntentView>?> HistoryAsync(Guid actor,Guid business,bool admin,int page,int size,CancellationToken ct);
}
