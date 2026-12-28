namespace PerTime.Operations;

public sealed class ReminderPreference
{
    public Guid CustomerRelationshipId { get; set; }
    public int Weekdays { get; set; }
    public bool Enabled { get; set; } = true;
    public int? LeadDays { get; set; }
    public bool SmsEnabled { get; set; }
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
