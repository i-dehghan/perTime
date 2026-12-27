namespace PerTime.Operations;

public sealed record SandboxCheckout(Guid IntentId,Guid BusinessId,string BusinessName,string Purpose,string AmountRial,string? PlanName,
    string State,string GatewayState,string? Reference);

/// <summary>Application boundary for SandboxPayments; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface ISandboxPayments
{
    Task<PaymentResult> InitiateAsync(Guid actor,Guid business,Guid request,string? purpose,string? amountRial,Guid? plan,CancellationToken ct);
    Task<SandboxCheckout?> CheckoutAsync(Guid actor,Guid id,CancellationToken ct);
    Task<PaymentOutcome> DecideAsync(Guid actor,Guid id,string? decision,CancellationToken ct);
}
