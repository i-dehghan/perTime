namespace PerTime.Operations;

public sealed record SmsClaim(Guid Id,long LocalId,string Mobile,string Message);
public sealed record SmsStatusClaim(Guid Id,long LocalId,DateTimeOffset CheckedUtc);
public sealed record SmsStatusObservation(long LocalId,int StatusCode,long? ProviderMessageId);
public enum SmsReconciliationOutcome { Settled, Unconfirmed, Conflict }

/// <summary>Application boundary for SmsOutbox; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface ISmsOutbox
{
    Task<List<Guid>> CandidatesAsync(DateTimeOffset cutover, Guid afterId,int limit,CancellationToken ct);
    Task<SmsClaim?> ClaimAsync(Guid notificationId,DateTimeOffset cutover,CancellationToken ct);
    Task MarkUnknownAsync(Guid id,CancellationToken ct);
    Task<List<Guid>> StatusCandidatesAsync(DateTimeOffset cutover,TimeSpan interval,CancellationToken ct);
    Task<SmsStatusClaim?> ClaimStatusAsync(Guid id,DateTimeOffset cutover,TimeSpan interval,CancellationToken ct);
    Task<SmsReconciliationOutcome> CompleteStatusAsync(SmsStatusClaim claim,SmsStatusObservation observation,CancellationToken ct);
    Task<WalletOutcome> AcceptAsync(Guid id,long providerId,CancellationToken ct);
}
