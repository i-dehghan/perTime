namespace PerTime.Operations;

public sealed class SubscriptionPlan
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public int DurationDays { get; set; }
    public long PriceRial { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedUtc { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; }
}

/// <summary>Server-recorded intent and immutable purchased plan/price snapshot.
/// Only a trusted gateway verification can settle this record.</summary>
public sealed class PaymentIntent
{
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public Guid OwnerAccountId { get; set; }
    public Guid RequestId { get; set; }
    public string Purpose { get; set; } = "";
    public string Gateway { get; set; } = "";
    public string? Authority { get; set; }
    public string? VerifiedReference { get; set; }
    public long AmountRial { get; set; }
    public Guid? PlanId { get; set; }
    public string? PlanName { get; set; }
    public int? DurationDays { get; set; }
    public string State { get; set; } = "created";
    public DateTimeOffset CreatedUtc { get; set; }
    public DateTimeOffset? SettledUtc { get; set; }
    public DateTimeOffset? FailedUtc { get; set; }
}

/// <summary>Isolated sandbox provider receipt. No real merchant or bank account.</summary>
public sealed class SandboxGatewayTransaction
{
    public Guid PaymentIntentId { get; set; }
    public string Authority { get; set; } = "";
    public string? Reference { get; set; }
    public long AmountRial { get; set; }
    public string State { get; set; } = "pending";
    public DateTimeOffset CreatedUtc { get; set; }
    public DateTimeOffset? DecidedUtc { get; set; }
}

public sealed class BusinessSubscription
{
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public Guid PlanId { get; set; }
    public string PlanName { get; set; } = "";
    public int DurationDays { get; set; }
    public long PriceRial { get; set; }
    public DateTimeOffset StartsUtc { get; set; }
    public DateTimeOffset EndsUtc { get; set; }
    public Guid GrantedByAccountId { get; set; }
    public Guid? VerifiedPaymentIntentId { get; set; }
    public Guid RequestId { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
}

// This receipt is persisted only by a trusted server-side payment verifier.
// No public endpoint creates or marks a receipt verified.
public sealed class VerifiedWalletPayment
{
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public string Gateway { get; set; } = "";
    public string Reference { get; set; } = "";
    public long AmountRial { get; set; }
    public DateTimeOffset VerifiedUtc { get; set; }
}

public sealed class SmsWalletEntry
{
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public long Sequence { get; set; }
    public string Kind { get; set; } = "";
    public Guid SourceId { get; set; }
    public Guid? VerifiedPaymentId { get; set; }
    public long AmountRial { get; set; }
    public long BalanceAfterRial { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
}

/// <summary>Append-only administrator-approved single-message price revisions.</summary>
public sealed class SmsTariffRevision
{
    public long Id { get; set; }
    public long AmountRial { get; set; }
    public Guid UpdatedByAccountId { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
}
