using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public enum TicketOutcome { Saved, NotFound, Invalid, Conflict }
public sealed record TicketResult(TicketOutcome Outcome,Guid? Id=null);
public sealed record TicketView(Guid Id,string Subject,string Status,string RequesterRole,Guid? BusinessId,DateTimeOffset CreatedUtc,DateTimeOffset UpdatedUtc);
public sealed record TicketMessageView(Guid Id,string ActorRole,string Body,DateTimeOffset CreatedUtc);
public sealed record TicketDetail(TicketView Ticket,List<TicketMessageView> Messages);

/// <summary>Central support only. No customer-to-business messages are possible:
/// a ticket is accessible to its requester in their original role and central admins.</summary>
public sealed class SupportTickets(OperationsDbContext db,TenantScope tenant,TimeProvider clock)
{
    private IQueryable<SupportTicket> Scope(Guid actor,string role)=>db.SupportTickets.AsNoTracking().Where(t=>
        db.AccountRoles.Any(r=>r.AccountId==actor&&r.Role==role)&&
        (role=="admin"||t.RequesterAccountId==actor&&t.RequesterRole==role));
    private static bool Valid(string? input,int max)=>input?.Trim() is {Length:>0} text&&text.Length<=max;
    private static TicketView View(SupportTicket t)=>new(t.Id,t.Subject,t.Status,t.RequesterRole,t.BusinessId,t.CreatedUtc,t.UpdatedUtc);

    public Task<List<TicketView>> ListAsync(Guid actor,string role,int skip,int take,CancellationToken ct)=>
        Scope(actor,role).OrderByDescending(t=>t.UpdatedUtc).ThenBy(t=>t.Id).Skip(skip).Take(take)
            .Select(t=>new TicketView(t.Id,t.Subject,t.Status,t.RequesterRole,t.BusinessId,t.CreatedUtc,t.UpdatedUtc)).ToListAsync(ct);

    public async Task<TicketDetail?> GetAsync(Guid actor,string role,Guid id,int skip,int take,CancellationToken ct)
    {
        var ticket=await Scope(actor,role).SingleOrDefaultAsync(t=>t.Id==id,ct);
        if(ticket is null)return null;
        return new(View(ticket),await db.SupportMessages.AsNoTracking().Where(m=>m.TicketId==id&&Scope(actor,role).Any(t=>t.Id==m.TicketId))
            .OrderBy(m=>m.CreatedUtc).ThenBy(m=>m.Id).Skip(skip).Take(take)
            .Select(m=>new TicketMessageView(m.Id,m.ActorRole,m.Body,m.CreatedUtc)).ToListAsync(ct));
    }

    public async Task<TicketResult> CreateAsync(Guid actor,string role,Guid? business,Guid request,string subject,string body,CancellationToken ct)
    {
        if(role is not ("customer" or "provider")||request==Guid.Empty||!Valid(subject,160)||!Valid(body,4000))return new(TicketOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        _=await db.Accounts.FromSql($"SELECT * FROM pertime.accounts WHERE \"Id\"={actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        if(!await db.AccountRoles.AnyAsync(r=>r.AccountId==actor&&r.Role==role,ct))return new(TicketOutcome.NotFound);
        var replay=await Scope(actor,role).SingleOrDefaultAsync(t=>t.RequestId==request,ct);
        if(replay is not null)
        {
            var original=await db.SupportMessages.AsNoTracking().SingleAsync(m=>m.TicketId==replay.Id&&m.RequestId==request,ct);
            return replay.Subject==subject.Trim()&&replay.BusinessId==business&&original.Body==body.Trim()?new(TicketOutcome.Saved,replay.Id):new(TicketOutcome.Conflict);
        }
        if(business is Guid tenantId)
        {
            var allowed=role=="provider"?tenant.OwnedBusinesses(actor):tenant.CustomerBusinesses(actor);
            if(!await allowed.AnyAsync(b=>b.Id==tenantId,ct))return new(TicketOutcome.NotFound);
        }
        var now=clock.GetUtcNow();var ticket=new SupportTicket{Id=Guid.NewGuid(),RequesterAccountId=actor,RequesterRole=role,BusinessId=business,RequestId=request,Subject=subject.Trim(),Status="open",CreatedUtc=now,UpdatedUtc=now};
        db.SupportTickets.Add(ticket);db.SupportMessages.Add(new SupportMessage{Id=Guid.NewGuid(),TicketId=ticket.Id,ActorAccountId=actor,ActorRole=role,RequestId=request,Body=body.Trim(),CreatedUtc=now});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(TicketOutcome.Saved,ticket.Id);
    }

    private async Task<SupportTicket?> LockAsync(Guid actor,string role,Guid id,CancellationToken ct)
    {
        if(!await Scope(actor,role).AnyAsync(t=>t.Id==id,ct))return null;
        var rows=await db.SupportTickets.FromSql($"SELECT * FROM pertime.support_tickets WHERE \"Id\"={id} FOR UPDATE").ToListAsync(ct);
        return rows.SingleOrDefault();
    }

    public async Task<TicketResult> ReplyAsync(Guid actor,string role,Guid id,Guid request,string body,CancellationToken ct)
    {
        if(request==Guid.Empty||!Valid(body,4000))return new(TicketOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var ticket=await LockAsync(actor,role,id,ct);
        if(ticket is null)return new(TicketOutcome.NotFound);
        var replay=await db.SupportMessages.AsNoTracking().SingleOrDefaultAsync(m=>m.TicketId==id&&m.RequestId==request,ct);
        if(replay is not null)return replay.ActorAccountId==actor&&replay.ActorRole==role&&replay.Body==body.Trim()?new(TicketOutcome.Saved,replay.Id):new(TicketOutcome.Conflict);
        if(ticket.Status is "closed" or "resolved")return new(TicketOutcome.Conflict);
        var now=clock.GetUtcNow();var message=new SupportMessage{Id=Guid.NewGuid(),TicketId=id,ActorAccountId=actor,ActorRole=role,RequestId=request,Body=body.Trim(),CreatedUtc=now};
        db.SupportMessages.Add(message);ticket.UpdatedUtc=now;if(role=="admin"&&ticket.Status=="open")ticket.Status="in_progress";
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(TicketOutcome.Saved,message.Id);
    }

    public async Task<TicketResult> ChangeStatusAsync(Guid actor,string role,Guid id,string state,CancellationToken ct)
    {
        if(role=="admin"?state is not ("in_progress" or "resolved" or "closed"):state!="closed")return new(TicketOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var ticket=await LockAsync(actor,role,id,ct);
        if(ticket is null)return new(TicketOutcome.NotFound);
        if(ticket.Status==state)return new(TicketOutcome.Saved,id);
        if(ticket.Status=="closed"||ticket.Status=="resolved"&&state!="closed")return new(TicketOutcome.Conflict);
        ticket.Status=state;ticket.UpdatedUtc=clock.GetUtcNow();await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(TicketOutcome.Saved,id);
    }
}
