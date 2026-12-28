namespace PerTime.Operations;

public sealed class SupportTicket
{
    public static SupportTicket Open(Guid id,Guid actor,string role,Guid? business,Guid request,string subject,DateTimeOffset now)
    {
        if(!TicketLifecycle.CanOpen(role)||request==Guid.Empty||!TicketLifecycle.ValidText(subject,160))
            throw new ArgumentException("Invalid ticket.");
        return new(){Id=id,RequesterAccountId=actor,RequesterRole=role,BusinessId=business,RequestId=request,
            Subject=subject.Trim(),Status="open",CreatedUtc=now,UpdatedUtc=now};
    }
    public SupportMessage? Reply(Guid messageId,Guid actor,string role,Guid request,string body,DateTimeOffset now)
    {
        if(!TicketLifecycle.CanReply(Status)||request==Guid.Empty||!TicketLifecycle.ValidText(body,4000))return null;
        var message=new SupportMessage{Id=messageId,TicketId=Id,ActorAccountId=actor,ActorRole=role,
            RequestId=request,Body=body.Trim(),CreatedUtc=now};
        UpdatedUtc=now;Status=TicketLifecycle.ReplyStatus(role,Status);return message;
    }
    public bool ChangeStatus(string role,string target,DateTimeOffset now)
    {
        if(!TicketLifecycle.CanRequestStatus(role,target)||!TicketLifecycle.CanTransition(Status,target))return false;
        if(Status!=target){Status=target;UpdatedUtc=now;}
        return true;
    }


    public Guid Id { get; internal set; }
    public Guid RequesterAccountId { get; internal set; }
    public string RequesterRole { get; internal set; } = "";
    public Guid? BusinessId { get; internal set; }
    public Guid RequestId { get; internal set; }
    public string Subject { get; internal set; } = "";
    public string Status { get; internal set; } = "open";
    public DateTimeOffset CreatedUtc { get; internal set; }
    public DateTimeOffset UpdatedUtc { get; internal set; }
}

public sealed class SupportMessage
{
    public Guid Id { get; internal set; }
    public Guid TicketId { get; internal set; }
    public Guid ActorAccountId { get; internal set; }
    public string ActorRole { get; internal set; } = "";
    public Guid RequestId { get; internal set; }
    public string Body { get; internal set; } = "";
    public DateTimeOffset CreatedUtc { get; internal set; }
}
