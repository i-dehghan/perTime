namespace PerTime.Operations;

public sealed class ReminderPreference
{
    public Guid CustomerRelationshipId { get; internal set; }
    public int Weekdays { get; internal set; }
    public bool Enabled { get; internal set; } = true;
    public int? LeadDays { get; internal set; }
    public bool SmsEnabled { get; internal set; }
}

public sealed class Notification
{
    public static Notification Raise(Guid recipient,Guid? business,string source,string kind,string message,DateTimeOffset now)
    {
        if(recipient==Guid.Empty||business==Guid.Empty||string.IsNullOrWhiteSpace(source)||
            string.IsNullOrWhiteSpace(kind)||string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("A recipient and durable source are required.");
        return new(){Id=Guid.NewGuid(),RecipientAccountId=recipient,BusinessId=business,
            SourceKey=source,Kind=kind,Message=message,CreatedUtc=now};
    }

    public Guid Id { get; internal set; }
    public Guid RecipientAccountId { get; internal set; }
    public Guid? BusinessId { get; internal set; }
    public string SourceKey { get; internal set; } = "";
    public string Kind { get; internal set; } = "";
    public string Message { get; internal set; } = "";
    public DateTimeOffset CreatedUtc { get; internal set; }
    public DateTimeOffset? ReadUtc { get; internal set; }
}

/// <summary>One durable external attempt per internal notification. Uncertain outcomes
/// retain a wallet reservation and are never automatically sent again.</summary>
public sealed class SmsDelivery
{
    public bool Accept(long providerId,DateTimeOffset now,int? statusCode=null)
    {
        if(providerId<=0)return false;
        if(State=="accepted")return ProviderMessageId==providerId;
        if(State is not ("sending" or "unknown"))return false;
        State="accepted";ProviderMessageId=providerId;CompletedUtc=now;
        if(statusCode.HasValue)LastStatusCode=statusCode;
        return true;
    }


    public Guid Id { get; internal set; }
    public long LocalId { get; internal set; }
    public Guid NotificationId { get; internal set; }
    public Guid BusinessId { get; internal set; }
    public Guid RecipientAccountId { get; internal set; }
    public long ChargeRial { get; internal set; }
    public long? TariffRevisionId { get; internal set; }
    public string State { get; internal set; } = "sending";
    public long? ProviderMessageId { get; internal set; }
    public DateTimeOffset CreatedUtc { get; internal set; }
    public DateTimeOffset? CompletedUtc { get; internal set; }
    public DateTimeOffset? LastStatusCheckUtc { get; internal set; }
    public int? LastStatusCode { get; internal set; }
}
