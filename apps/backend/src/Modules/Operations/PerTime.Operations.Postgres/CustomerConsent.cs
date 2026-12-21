using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public enum ConsentOutcome { Saved, NotFound, Invalid, Conflict }
public sealed record ConsentResult(ConsentOutcome Outcome,Guid? RelationshipId=null);
public sealed record CustomerConsentView(Guid RelationshipId,Guid BusinessId,string BusinessName,string State,DateTimeOffset RequestedUtc,DateTimeOffset? ConsentedUtc);
public sealed record ProviderConsentView(Guid Id,string State,string MobileHint,DateTimeOffset RequestedUtc);
public sealed class CustomerConsent(OperationsDbContext db,TenantScope tenant,TimeProvider clock)
{
    public async Task<ConsentResult> RequestAsync(Guid provider,Guid business,string canonicalMobile,CancellationToken ct)
    {
        if(canonicalMobile.Length!=13||!canonicalMobile.StartsWith("+989",StringComparison.Ordinal)||
           !canonicalMobile.AsSpan(1).ToString().All(char.IsAsciiDigit))return new(ConsentOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var locked=await db.Businesses.FromSql($"SELECT * FROM pertime.businesses WHERE \"Id\"={business} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        if(locked.Count!=1||!await tenant.OwnedBusinesses(provider).AnyAsync(b=>b.Id==business,ct))return new(ConsentOutcome.NotFound);
        var rows=await db.CustomerRelationships.FromSql($"SELECT * FROM pertime.customer_relationships WHERE \"BusinessId\"={business} AND \"Mobile\"={canonicalMobile} FOR UPDATE").ToListAsync(ct);
        var existing=rows.SingleOrDefault();
        if(existing is not null)
        {
            // Repeated pending requests are idempotent. Explicit rejected/revoked consent
            // cannot be silently re-opened by the provider.
            if(existing.ConsentState=="pending")return new(ConsentOutcome.Saved,existing.Id);
            return new(ConsentOutcome.Conflict);
        }
        // Never look up or reveal whether this number has an account. Bind only on customer acceptance.
        var row=new CustomerRelationship{Id=Guid.NewGuid(),BusinessId=business,Mobile=canonicalMobile,DisplayName="",ConsentState="pending",CreatedUtc=clock.GetUtcNow()};
        db.CustomerRelationships.Add(row);Event(row,provider,"pending");await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return new(ConsentOutcome.Saved,row.Id);
    }

    public async Task<List<CustomerConsentView>> CustomerRequestsAsync(Guid customer,CancellationToken ct)
    {
        return await (from a in db.Accounts.AsNoTracking().Where(a=>a.Id==customer&&db.AccountRoles.Any(r=>r.AccountId==a.Id&&r.Role=="customer"))
            join r in db.CustomerRelationships.AsNoTracking() on a.Mobile equals r.Mobile
            join b in db.Businesses.AsNoTracking() on r.BusinessId equals b.Id
            where r.CustomerAccountId==null||r.CustomerAccountId==customer
            orderby r.CreatedUtc descending,r.Id
            select new CustomerConsentView(r.Id,b.Id,b.Name,r.ConsentState,r.CreatedUtc,r.ConsentedUtc)).ToListAsync(ct);
    }

    public async Task<List<ProviderConsentView>?> ProviderRequestsAsync(Guid provider,Guid business,CancellationToken ct)
    {
        if(!await tenant.OwnedBusinesses(provider).AnyAsync(b=>b.Id==business,ct))return null;
        // Pending/denied views expose only the request reference and state, no customer profile or account existence.
        return await db.CustomerRelationships.AsNoTracking().Where(r=>r.BusinessId==business)
            .OrderByDescending(r=>r.CreatedUtc).Select(r=>new ProviderConsentView(r.Id,r.ConsentState,"••••"+r.Mobile.Substring(9),r.CreatedUtc)).ToListAsync(ct);
    }

    public async Task<ConsentResult> DecideAsync(Guid customer,Guid relationship,string decision,CancellationToken ct)
    {
        if(decision is not ("granted" or "rejected" or "revoked"))return new(ConsentOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var account=await db.Accounts.AsNoTracking().Where(a=>a.Id==customer&&db.AccountRoles.Any(r=>r.AccountId==a.Id&&r.Role=="customer")).SingleOrDefaultAsync(ct);
        if(account is null)return new(ConsentOutcome.NotFound);
        var rows=await db.CustomerRelationships.FromSql($"""
            SELECT * FROM pertime.customer_relationships WHERE "Id"={relationship} AND "Mobile"={account.Mobile}
            AND ("CustomerAccountId" IS NULL OR "CustomerAccountId"={customer}) FOR UPDATE
            """).ToListAsync(ct);
        var row=rows.SingleOrDefault();
        if(row is null)return new(ConsentOutcome.NotFound);
        if(row.ConsentState==decision)return new(ConsentOutcome.Saved,row.Id);
        if(decision=="revoked"?row.ConsentState!="granted":row.ConsentState!="pending")return new(ConsentOutcome.Conflict);
        if(decision=="granted"&&await db.CustomerRelationships.AnyAsync(r=>r.BusinessId==row.BusinessId&&r.CustomerAccountId==customer&&r.Id!=row.Id,ct))
            return new(ConsentOutcome.Conflict);
        row.ConsentState=decision;
        // A rejecting customer is not bound to the business; audit contains only server-side actor.
        if(decision=="granted"){row.CustomerAccountId=customer;row.DisplayName=account.DisplayName;row.ConsentedUtc=clock.GetUtcNow();}
        Event(row,customer,decision);
        // Delivery is an internal, durable notification in the same commit as the
        // decision. The provider receives only a masked number, never personal profile data.
        var business=await db.Businesses.AsNoTracking().SingleAsync(b=>b.Id==row.BusinessId,ct);
        var state=decision switch{"granted"=>"پذیرفته شد","rejected"=>"رد شد",_=>"لغو شد"};
        var hint="••••"+account.Mobile[^4..];
        db.Notifications.AddRange(
            new Notification{Id=Guid.NewGuid(),RecipientAccountId=business.OwnerAccountId,BusinessId=business.Id,
                SourceKey=$"relationship:{row.Id:N}:provider:{decision}",Kind="relationship_"+decision,
                Message=$"درخواست عضویت مشتری {hint} در {business.Name} {state}.",CreatedUtc=clock.GetUtcNow()},
            new Notification{Id=Guid.NewGuid(),RecipientAccountId=customer,BusinessId=business.Id,
                SourceKey=$"relationship:{row.Id:N}:customer:{decision}",Kind="relationship_customer_"+decision,
                Message=$"درخواست عضویت شما در {business.Name} {state}.",CreatedUtc=clock.GetUtcNow()});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(ConsentOutcome.Saved,row.Id);
    }

    private void Event(CustomerRelationship row,Guid actor,string state)=>db.ConsentEvents.Add(new ConsentEvent{Id=Guid.NewGuid(),BusinessId=row.BusinessId,
        CustomerRelationshipId=row.Id,ActorAccountId=actor,State=state,CreatedUtc=clock.GetUtcNow()});
}
