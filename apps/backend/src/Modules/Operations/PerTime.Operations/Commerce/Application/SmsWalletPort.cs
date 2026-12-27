namespace PerTime.Operations;

public enum WalletOutcome { Saved, NotFound, Invalid, Conflict, Insufficient }
public sealed record WalletResult(WalletOutcome Outcome, long? BalanceRial = null);
public sealed record WalletMovementView(Guid Id,long Sequence,string Kind,string AmountRial,string BalanceAfterRial,DateTimeOffset CreatedUtc);
public sealed record SmsDeliveryView(Guid Id,string LocalId,string State,string ChargeRial,string? ProviderMessageId,DateTimeOffset CreatedUtc,DateTimeOffset? LastStatusCheckUtc,int? LastStatusCode);
public sealed record WalletView(string BalanceRial,List<WalletMovementView> Entries,string AvailableRial,string ReservedRial,List<SmsDeliveryView> Deliveries);

/// <summary>Application boundary for SmsWallet; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface ISmsWallet
{
    Task<WalletResult> CreditVerifiedPaymentAsync(Guid paymentId,CancellationToken ct);
    Task<WalletResult> DebitAsync(Guid business,Guid operation,long amountRial,CancellationToken ct);
    Task<WalletView?> ReadAsync(Guid actor,Guid business,bool admin,int page,int size,CancellationToken ct);
}
