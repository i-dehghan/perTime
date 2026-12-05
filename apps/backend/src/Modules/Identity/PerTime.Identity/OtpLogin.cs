using System.Text.Json.Serialization;

namespace PerTime.Identity;

public interface IOtpChallenges
{
    Task<PendingOtpDelivery?> TryIssueAsync(IranianMobileNumber destination, CancellationToken cancellationToken);

    Task<bool> TryConsumeAsync(
        IranianMobileNumber destination, Guid challengeId, string? code, CancellationToken cancellationToken);
}

public interface IOtpDelivery
{
    Task SendAsync(IranianMobileNumber destination, string code, CancellationToken cancellationToken);
}

public sealed class OtpLogin(IOtpChallenges challenges, IOtpDelivery delivery)
{
    public async Task<Guid?> RequestAsync(IranianMobileNumber destination, CancellationToken cancellationToken)
    {
        var pending = await challenges.TryIssueAsync(destination, cancellationToken);
        if (pending is null)
        {
            return null;
        }

        await delivery.SendAsync(destination, pending.Code, cancellationToken);
        return pending.ChallengeId;
    }

    public Task<bool> VerifyAsync(
        IranianMobileNumber destination, Guid challengeId, string? code, CancellationToken cancellationToken) =>
        challenges.TryConsumeAsync(destination, challengeId, code, cancellationToken);
}

public sealed class PendingOtpDelivery(Guid challengeId, string code)
{
    public Guid ChallengeId { get; } = challengeId;

    [JsonIgnore]
    public string Code { get; } = code;
}
