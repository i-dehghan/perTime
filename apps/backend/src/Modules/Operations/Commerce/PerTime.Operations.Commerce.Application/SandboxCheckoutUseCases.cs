using System.Globalization;

namespace PerTime.Operations;

/// <summary>Only registered when the existing server-side sandbox gate enables checkout.</summary>
public sealed class SandboxCheckoutUseCases(ISandboxPayments store)
{
    public static bool ValidInitiation(string? purpose,string? amount,Guid? plan)=>
        purpose=="wallet"&&plan is null&&long.TryParse(amount,NumberStyles.None,CultureInfo.InvariantCulture,out var value)&&value>0||
        purpose=="subscription"&&amount is null&&plan is Guid;
    public Task<PaymentResult> InitiateAsync(Guid actor,Guid business,Guid request,string? purpose,string? amount,Guid? plan,CancellationToken ct)=>
        ValidInitiation(purpose,amount,plan)?store.InitiateAsync(actor,business,request,purpose,amount,plan,ct):Task.FromResult(new PaymentResult(PaymentOutcome.Invalid));
    public Task<SandboxCheckout?> CheckoutAsync(Guid actor,Guid id,CancellationToken ct)=>store.CheckoutAsync(actor,id,ct);
    public Task<PaymentOutcome> DecideAsync(Guid actor,Guid id,string? decision,CancellationToken ct)=>
        decision is "paid" or "failed"?store.DecideAsync(actor,id,decision,ct):Task.FromResult(PaymentOutcome.Invalid);
}
