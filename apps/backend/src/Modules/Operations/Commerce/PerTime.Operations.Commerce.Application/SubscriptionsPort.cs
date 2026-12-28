namespace PerTime.Operations;

public sealed record PlanInput(string Name,int DurationDays,long PriceRial,bool IsActive);
public sealed record PlanView(Guid Id,string Name,int DurationDays,long PriceRial,bool IsActive);
public sealed record SubscriptionView(Guid Id,Guid PlanId,string PlanName,int DurationDays,long PriceRial,DateTimeOffset StartsUtc,DateTimeOffset EndsUtc,string State,string Source);
public sealed record SubscriptionBusiness(Guid Id,string Name);
public enum SubscriptionOutcome { Saved, NotFound, Invalid, Conflict }
public sealed record SubscriptionResult(SubscriptionOutcome Outcome,Guid? Id=null);

/// <summary>Application boundary for Subscriptions; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface ISubscriptions
{
    Task<List<PlanView>> PlansAsync(bool activeOnly,CancellationToken ct);
    Task<List<SubscriptionBusiness>?> BusinessesAsync(Guid admin,CancellationToken ct);
    Task<SubscriptionResult> SavePlanAsync(Guid admin,Guid? id,PlanInput input,CancellationToken ct);
    Task<SubscriptionResult> GrantAsync(Guid admin,Guid business,Guid planId,Guid requestId,CancellationToken ct);
    Task<List<SubscriptionView>?> HistoryAsync(Guid actor,Guid business,bool admin,CancellationToken ct);
}
