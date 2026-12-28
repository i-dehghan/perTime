namespace PerTime.Operations;

public enum TicketOutcome { Saved, NotFound, Invalid, Conflict }
public sealed record TicketResult(TicketOutcome Outcome,Guid? Id=null);
public sealed record TicketView(Guid Id,string Subject,string Status,string RequesterRole,Guid? BusinessId,DateTimeOffset CreatedUtc,DateTimeOffset UpdatedUtc);
public sealed record TicketMessageView(Guid Id,string ActorRole,string Body,DateTimeOffset CreatedUtc);
public sealed record TicketDetail(TicketView Ticket,List<TicketMessageView> Messages);

/// <summary>Application boundary for SupportTickets; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface ISupportTickets
{
    Task<List<TicketView>> ListAsync(Guid actor,string role,int skip,int take,CancellationToken ct);
    Task<TicketDetail?> GetAsync(Guid actor,string role,Guid id,int skip,int take,CancellationToken ct);
    Task<TicketResult> CreateAsync(Guid actor,string role,Guid? business,Guid request,string subject,string body,CancellationToken ct);
    Task<TicketResult> ReplyAsync(Guid actor,string role,Guid id,Guid request,string body,CancellationToken ct);
    Task<TicketResult> ChangeStatusAsync(Guid actor,string role,Guid id,string state,CancellationToken ct);
}
