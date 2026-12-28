namespace PerTime.Operations;

/// <summary>Validate the intent before entering the consent transaction. Actor and relationship
/// scope are independently rechecked by the adapter while the row is locked.</summary>
public sealed class ConsentUseCases(ICustomerConsent store)
{
    public Task<ConsentResult> RequestAsync(Guid actor,Guid business,string mobile,CancellationToken ct)=>
        CustomerRelationship.ValidCanonicalMobile(mobile)?store.RequestAsync(actor,business,mobile,ct):Task.FromResult(new ConsentResult(ConsentOutcome.Invalid));
    public Task<ConsentResult> DecideAsync(Guid actor,Guid relationship,string decision,CancellationToken ct)=>
        CustomerRelationship.ValidDecision(decision)?store.DecideAsync(actor,relationship,decision,ct):Task.FromResult(new ConsentResult(ConsentOutcome.Invalid));
    public Task<ConsentResult> RequestByCustomerAsync(Guid account,Guid business,CancellationToken ct)=>
        business!=Guid.Empty?store.RequestByCustomerAsync(account,business,ct):Task.FromResult(new ConsentResult(ConsentOutcome.Invalid));
    public Task<ConsentResult> DecideByProviderAsync(Guid actor,Guid business,Guid id,string decision,CancellationToken ct)=>
        decision is "granted" or "rejected"?store.DecideByProviderAsync(actor,business,id,decision,ct):Task.FromResult(new ConsentResult(ConsentOutcome.Invalid));
    public Task<List<ProviderConsentView>?> ProviderRequestsAsync(Guid actor,Guid business,CancellationToken ct)=>store.ProviderRequestsAsync(actor,business,ct);
    public Task<List<CustomerConsentView>> CustomerRequestsAsync(Guid actor,CancellationToken ct)=>store.CustomerRequestsAsync(actor,ct);
}
