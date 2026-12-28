namespace PerTime.Operations;

public sealed class CustomerRelationship
{
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public Guid? CustomerAccountId { get; set; }
    public string Mobile { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string ConsentState { get; set; } = "pending";
    public DateTimeOffset? ConsentedUtc { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
}

public sealed class CustomerCheckIn
{
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public Guid CustomerRelationshipId { get; set; }
    public Guid CustomerAccountId { get; set; }
    public string TokenDigest { get; set; } = "";
    public DateTimeOffset IssuedUtc { get; set; }
    public DateTimeOffset ExpiresUtc { get; set; }
    public DateTimeOffset? RevokedUtc { get; set; }
    public DateTimeOffset? RedeemedUtc { get; set; }
    public Guid? RedeemedByAccountId { get; set; }
}

/// <summary>One-time business-issued membership invitation. Redemption only creates or identifies a pending consent request.</summary>
public sealed class MembershipInvitation
{
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public Guid ProviderAccountId { get; set; }
    public string TokenDigest { get; set; } = "";
    public DateTimeOffset IssuedUtc { get; set; }
    public DateTimeOffset ExpiresUtc { get; set; }
    public DateTimeOffset? RevokedUtc { get; set; }
    public DateTimeOffset? RedeemedUtc { get; set; }
    public Guid? RedeemedByAccountId { get; set; }
    public Guid? RedeemedRelationshipId { get; set; }
}

public sealed class ConsentEvent
{
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public Guid CustomerRelationshipId { get; set; }
    public Guid ActorAccountId { get; set; }
    public string State { get; set; } = "";
    public DateTimeOffset CreatedUtc { get; set; }
}
