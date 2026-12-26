namespace PerTime.Operations;

// Production data model. Authentication, consent workflows and tenant-aware services
// are implemented in subsequent stages; entities have no storage dependencies.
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
public sealed class ServiceCategory
{
    public Guid Id { get; set; }
    public Guid? ParentId { get; set; }
    public int? DefaultIntervalDays { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
}
public sealed class Business
{
    public Guid Id { get; set; }
    public Guid OwnerAccountId { get; set; }
    public int BookingCapacity { get; set; } = 1;
    public int BookingSlotMinutes { get; set; } = BookingAvailability.DefaultSlotMinutes;
    public Guid? CreationRequestId { get; set; }
    public string ContactFirstName { get; set; } = "";
    public string ContactLastName { get; set; } = "";
    public Guid? CategoryId { get; set; }
    public string Name { get; set; } = "";
    public string Province { get; set; } = "";
    public string City { get; set; } = "";
    public string Address { get; set; } = "";
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
}
/// <summary>One current, server-normalized raster cover per business.</summary>
public sealed class BusinessPhoto
{
    public Guid BusinessId { get; set; }
    public byte[] Jpeg { get; set; } = [];
    public DateTimeOffset UpdatedUtc { get; set; }
}
/// <summary>Customer-owned bookmark for a connected business. Removing a bookmark
/// changes state without deleting historical preference data.</summary>
public sealed class CustomerSavedBusiness
{
    public Guid AccountId { get; set; }
    public Guid BusinessId { get; set; }
    public bool IsSaved { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; }
}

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
public sealed class BusinessService
{
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public Guid CategoryId { get; set; }
    public string Name { get; set; } = "";
    public int IntervalDays { get; set; }
    public bool IsActive { get; set; } = true;
}
public sealed class FieldDefinition
{
    public Guid Id { get; set; }
    public Guid CategoryId { get; set; }
    public string Label { get; set; } = "";
    public string Type { get; set; } = "";
    public bool Required { get; set; }
    public string OptionsJson { get; set; } = "[]";
    public int Version { get; set; } = 1;
    public bool IsActive { get; set; } = true;
}
/// <summary>Immutable provider-owned optional field definition for one offered service.
/// Activation changes are separate from definition identity and historical snapshots.</summary>
public sealed class ServiceFieldDefinition
{
    public Guid Id { get; set; }
    public Guid BusinessServiceId { get; set; }
    public string Label { get; set; } = "";
    public string Type { get; set; } = "";
    public string OptionsJson { get; set; } = "[]";
    public bool IsActive { get; set; } = true;
}
public sealed class ServiceVisit
{
    public Guid? CreationRequestId { get; set; }
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public Guid CustomerRelationshipId { get; set; }
    public Guid BusinessServiceId { get; set; }
    public string ServiceName { get; set; } = "";
    public DateOnly VisitedOn { get; set; }
    public DateOnly BaseDue { get; set; }
    public DateOnly ProviderDue { get; set; }
    public string Note { get; set; } = "";
    public DateTimeOffset CreatedUtc { get; set; }
}
public sealed class VisitFieldValue
{
    public Guid VisitId { get; set; }
    public Guid DefinitionId { get; set; }
    public int DefinitionVersion { get; set; }
    public string Label { get; set; } = "";
    public string Type { get; set; } = "";
    public bool Required { get; set; }
    public string OptionsJson { get; set; } = "[]";
    public string Value { get; set; } = "";
}
/// <summary>Independent optional service-field snapshot; both foreign keys bind
/// to the same service, and legacy category field snapshots remain unchanged.</summary>
public sealed class ServiceVisitFieldValue
{
    public Guid VisitId { get; set; }
    public Guid DefinitionId { get; set; }
    public Guid BusinessServiceId { get; set; }
    public string Label { get; set; } = "";
    public string Type { get; set; } = "";
    public string OptionsJson { get; set; } = "[]";
    public string Value { get; set; } = "";
}
public sealed class ReminderPreference
{
    public Guid CustomerRelationshipId { get; set; }
    public int Weekdays { get; set; }
    public bool Enabled { get; set; } = true;
    public int? LeadDays { get; set; }
    public bool SmsEnabled { get; set; }
}
public sealed class VisitDueOverride
{
    public Guid VisitId { get; set; }
    public Guid AccountId { get; set; }
    public DateOnly? OverrideDate { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; }
}
public sealed class WorkInterval
{
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public int Weekday { get; set; }
    public int Ordinal { get; set; }
    public bool IsActive { get; set; } = true;
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
}
public sealed class Holiday
{
    public bool IsActive { get; set; } = true;
    public Guid BusinessId { get; set; }
    public DateOnly Date { get; set; }
}
public sealed class Booking
{
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public Guid CustomerRelationshipId { get; set; }
    public Guid BusinessServiceId { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public string Status { get; set; } = "pending";
    public DateTimeOffset CreatedUtc { get; set; }
}
public sealed class BookingEvent
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public Guid ActorAccountId { get; set; }
    public string Action { get; set; } = "";
    public DateOnly Date { get; set; }
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
}
public sealed class Notification
{
    public Guid Id { get; set; }
    public Guid RecipientAccountId { get; set; }
    public Guid? BusinessId { get; set; }
    public string SourceKey { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTimeOffset CreatedUtc { get; set; }
    public DateTimeOffset? ReadUtc { get; set; }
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

/// <summary>One durable external attempt per internal notification. Uncertain outcomes
/// retain a wallet reservation and are never automatically sent again.</summary>
public sealed class SmsDelivery
{
    public Guid Id { get; set; }
    public long LocalId { get; set; }
    public Guid NotificationId { get; set; }
    public Guid BusinessId { get; set; }
    public Guid RecipientAccountId { get; set; }
    public long ChargeRial { get; set; }
    public long? TariffRevisionId { get; set; }
    public string State { get; set; } = "sending";
    public long? ProviderMessageId { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
    public DateTimeOffset? CompletedUtc { get; set; }
    public DateTimeOffset? LastStatusCheckUtc { get; set; }
    public int? LastStatusCode { get; set; }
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

public sealed class SupportTicket
{
    public Guid Id { get; set; }
    public Guid RequesterAccountId { get; set; }
    public string RequesterRole { get; set; } = "";
    public Guid? BusinessId { get; set; }
    public Guid RequestId { get; set; }
    public string Subject { get; set; } = "";
    public string Status { get; set; } = "open";
    public DateTimeOffset CreatedUtc { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; }
}

public sealed class SupportMessage
{
    public Guid Id { get; set; }
    public Guid TicketId { get; set; }
    public Guid ActorAccountId { get; set; }
    public string ActorRole { get; set; } = "";
    public Guid RequestId { get; set; }
    public string Body { get; set; } = "";
    public DateTimeOffset CreatedUtc { get; set; }
}

public sealed class PlatformSettings
{
    public int Id { get; set; }
    public int DefaultReminderLeadDays { get; set; }
    public Guid UpdatedByAccountId { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; }
}

public sealed class CapacityWatch
{
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public Guid CustomerRelationshipId { get; set; }
    public Guid CustomerAccountId { get; set; }
    public Guid BusinessServiceId { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedUtc { get; set; }
    public DateTimeOffset? FulfilledUtc { get; set; }
}
