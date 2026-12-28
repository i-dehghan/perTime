namespace PerTime.Operations;

public sealed class SubscriptionUseCases(ISubscriptions store)
{
    public Task<SubscriptionResult> GrantAsync(Guid actor,Guid business,Guid planId,Guid requestId,CancellationToken ct)=>
        requestId!=Guid.Empty?store.GrantAsync(actor,business,planId,requestId,ct):Task.FromResult(new SubscriptionResult(SubscriptionOutcome.Invalid));
    public Task<SubscriptionResult> SavePlanAsync(Guid actor,Guid? id,PlanInput input,CancellationToken ct)=>
        store.SavePlanAsync(actor,id,input with{Name=input.Name?.Trim()!},ct);
    public Task<List<PlanView>> PlansAsync(bool activeOnly,CancellationToken ct)=>store.PlansAsync(activeOnly,ct);
    public Task<List<SubscriptionBusiness>?> BusinessesAsync(Guid actor,CancellationToken ct)=>store.BusinessesAsync(actor,ct);
    public Task<List<SubscriptionView>?> HistoryAsync(Guid actor,Guid business,bool admin,CancellationToken ct)=>store.HistoryAsync(actor,business,admin,ct);
}
