namespace PerTime.Operations;

public enum ConsentOutcome { Saved, NotFound, Invalid, Conflict }
/// <summary>Internal recipient pair from an actual committed transition. Never part of an HTTP response.</summary>
public sealed record ConsentChange(Guid Customer,Guid Provider);
public sealed record ConsentResult(ConsentOutcome Outcome,Guid? RelationshipId=null,ConsentChange? Change=null);
public sealed record CustomerConsentView(Guid RelationshipId,Guid BusinessId,string BusinessName,string State,DateTimeOffset RequestedUtc,DateTimeOffset? ConsentedUtc,string Direction="provider");
public sealed record ProviderConsentView(Guid Id,string State,string MobileHint,DateTimeOffset RequestedUtc,string Direction="provider");

/// <summary>Application boundary for CustomerConsent; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface ICustomerConsent
{
    Task<ConsentResult> RequestAsync(Guid provider,Guid business,string canonicalMobile,CancellationToken ct);
    Task<ConsentResult> RequestByCustomerAsync(Guid customer,Guid business,CancellationToken ct);
    Task<ConsentResult> DecideByProviderAsync(Guid provider,Guid business,Guid relationship,string decision,CancellationToken ct);
    Task<List<CustomerConsentView>> CustomerRequestsAsync(Guid customer,CancellationToken ct);
    Task<List<ProviderConsentView>?> ProviderRequestsAsync(Guid provider,Guid business,CancellationToken ct);
    Task<ConsentResult> DecideAsync(Guid customer,Guid relationship,string decision,CancellationToken ct);
}
