namespace PerTime.Operations;

public sealed class Account
{
    public Guid Id { get; set; }
    public string Mobile { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public DateTimeOffset CreatedUtc { get; set; }
}

public sealed class AccountRole
{
    public Guid AccountId { get; set; }
    public string Role { get; set; } = "";
}

/// <summary>Singleton audit for explicit one-time operator provisioning of the initial administrator.</summary>
public sealed class InitialAdminAudit
{
    public int Id { get; set; }
    public Guid AccountId { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
}

public sealed class AccountSession
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public string Role { get; set; } = "";
    public string TokenDigest { get; set; } = "";
    public DateTimeOffset IssuedUtc { get; set; }
    public DateTimeOffset ExpiresUtc { get; set; }
    public DateTimeOffset? RevokedUtc { get; set; }
}
