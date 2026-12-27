namespace PerTime.Operations;

public sealed record SessionIdentity(Guid SessionId,Guid AccountId,string Role,DateTimeOffset ExpiresUtc);
public sealed class IssuedSession
{
    public required SessionIdentity Identity { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public required string Token { get; init; }
}

/// <summary>Application boundary for AccountSessions; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IAccountSessions
{
    Task<IssuedSession?> IssueAsync(Guid accountId,string role,TimeSpan lifetime,CancellationToken ct);
    Task<SessionIdentity?> ValidateAsync(string? token,CancellationToken ct);
    Task RevokeAsync(string? token,CancellationToken ct);
    Task<bool> RevokeForRoleAsync(string? token,string role,CancellationToken ct);
}
