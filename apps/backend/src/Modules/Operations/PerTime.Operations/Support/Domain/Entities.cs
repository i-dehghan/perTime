namespace PerTime.Operations;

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
