namespace PerTime.Operations;

public sealed record PushDestination(string Endpoint,string PublicKey,string AuthSecret);
public sealed record PushReminderClaim(Guid NotificationId,Guid SubscriptionId,Guid AccountId,PushDestination Destination,int Attempts,DateTimeOffset ExpiresUtc);
public sealed record PushReminderCandidate(Guid NotificationId,Guid SubscriptionId);

/// <summary>Application boundary for AppointmentPushStore; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IAppointmentPushStore
{
    Task<BookingOutcome> SubscribeAsync(Guid account,PushDestination destination,CancellationToken ct);
    Task RevokeAsync(Guid account,string endpoint,CancellationToken ct);
    Task<List<PushReminderCandidate>> CandidatesAsync(DateTimeOffset cutover,Guid afterNotice,Guid afterSubscription,CancellationToken ct);
    Task<PushReminderClaim?> ClaimAsync(PushReminderCandidate candidate,DateTimeOffset cutover,CancellationToken ct);
    Task CompleteAsync(PushReminderClaim claim,string outcome,CancellationToken ct);
}
