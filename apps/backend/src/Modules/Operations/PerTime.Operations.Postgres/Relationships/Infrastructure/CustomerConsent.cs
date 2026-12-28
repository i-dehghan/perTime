using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed class CustomerConsent(OperationsDbContext db,TenantScope tenant,TimeProvider clock) : ICustomerConsent
{
    public async Task<ConsentResult> RequestAsync(Guid provider,Guid business,string canonicalMobile,CancellationToken ct)
    {
        if(!CustomerRelationship.ValidCanonicalMobile(canonicalMobile))return new(ConsentOutcome.Invalid);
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
        var row=CustomerRelationship.Request(Guid.NewGuid(),business,canonicalMobile,clock.GetUtcNow());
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
            select new CustomerConsentView(r.Id,b.Id,b.Name,r.ConsentState,r.CreatedUtc,r.ConsentedUtc,r.Direction)).ToListAsync(ct);
    }

    public async Task<List<ProviderConsentView>?> ProviderRequestsAsync(Guid provider,Guid business,CancellationToken ct)
    {
        if(!await tenant.OwnedBusinesses(provider).AnyAsync(b=>b.Id==business,ct))return null;
        // Pending/denied views expose only the request reference and state, no customer profile or account existence.
        return await db.CustomerRelationships.AsNoTracking().Where(r=>r.BusinessId==business)
            .OrderByDescending(r=>r.CreatedUtc).Select(r=>new ProviderConsentView(r.Id,r.ConsentState,"••••"+r.Mobile.Substring(9),r.CreatedUtc,r.Direction)).ToListAsync(ct);
    }

    public async Task<ConsentResult> DecideAsync(Guid customer,Guid relationship,string decision,CancellationToken ct)
    {
        if(!CustomerRelationship.ValidDecision(decision))return new(ConsentOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var account=await db.Accounts.AsNoTracking().Where(a=>a.Id==customer&&db.AccountRoles.Any(r=>r.AccountId==a.Id&&r.Role=="customer")).SingleOrDefaultAsync(ct);
        if(account is null)return new(ConsentOutcome.NotFound);
        var rows=await db.CustomerRelationships.FromSql($"""
            SELECT * FROM pertime.customer_relationships WHERE "Id"={relationship} AND "Mobile"={account.Mobile}
            AND ("CustomerAccountId" IS NULL OR "CustomerAccountId"={customer}) FOR UPDATE
            """).ToListAsync(ct);
        var row=rows.SingleOrDefault();
        if(row is null)return new(ConsentOutcome.NotFound);
        if(!row.CanDecide(customer,decision))return new(ConsentOutcome.Conflict);
        if(row.ConsentState==decision)return new(ConsentOutcome.Saved,row.Id);
        if(decision=="granted"&&await db.CustomerRelationships.AnyAsync(r=>r.BusinessId==row.BusinessId&&r.CustomerAccountId==customer&&r.Id!=row.Id,ct))
            return new(ConsentOutcome.Conflict);
        if(!row.Decide(customer,account.DisplayName,decision,clock.GetUtcNow()))return new(ConsentOutcome.Conflict);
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
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(ConsentOutcome.Saved,row.Id,new(customer,business.OwnerAccountId));
    }

    public async Task<ConsentResult> RequestByCustomerAsync(Guid customer,Guid business,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var account=await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a=>a.Id==customer&&db.AccountRoles.Any(r=>r.AccountId==a.Id&&r.Role=="customer"),ct);
        if(account is null)return new(ConsentOutcome.NotFound);
        var locked=await db.Businesses.FromSql($"SELECT * FROM pertime.businesses WHERE \"Id\"={business} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        if(locked.Count!=1||!await tenant.ExploreBusinesses(customer).AnyAsync(b=>b.Id==business,ct))return new(ConsentOutcome.NotFound);
        if(locked[0].OwnerAccountId==customer)return new(ConsentOutcome.Conflict);
        var existing=await db.CustomerRelationships.SingleOrDefaultAsync(r=>r.BusinessId==business&&r.Mobile==account.Mobile,ct);
        if(existing is not null)return existing.ConsentState=="pending"&&(existing.CustomerAccountId is null||existing.CustomerAccountId==customer)?new(ConsentOutcome.Saved,existing.Id):new(ConsentOutcome.Conflict);
        if(await db.CustomerRelationships.AnyAsync(r=>r.BusinessId==business&&r.CustomerAccountId==customer,ct))return new(ConsentOutcome.Conflict);
        var row=CustomerRelationship.RequestByCustomer(Guid.NewGuid(),business,customer,account.Mobile,clock.GetUtcNow());
        db.CustomerRelationships.Add(row);Event(row,customer,"pending");
        db.Notifications.Add(new Notification{Id=Guid.NewGuid(),RecipientAccountId=locked[0].OwnerAccountId,BusinessId=business,
            SourceKey=$"relationship:{row.Id:N}:provider:request",Kind="relationship_request",
            Message=$"درخواست جدید عضویت مشتری ••••{account.Mobile[^4..]} در {locked[0].Name}.",CreatedUtc=clock.GetUtcNow()});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(ConsentOutcome.Saved,row.Id,new(customer,locked[0].OwnerAccountId));
    }

    public async Task<ConsentResult> DecideByProviderAsync(Guid provider,Guid business,Guid relationship,string decision,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(!await tenant.OwnedBusinesses(provider).AnyAsync(b=>b.Id==business,ct))return new(ConsentOutcome.NotFound);
        var rows=await db.CustomerRelationships.FromSql($"SELECT * FROM pertime.customer_relationships WHERE \"BusinessId\"={business} AND \"Id\"={relationship} FOR UPDATE").ToListAsync(ct);
        var row=rows.SingleOrDefault();
        if(row is null)return new(ConsentOutcome.NotFound);
        if(row.Direction!="customer"||row.CustomerAccountId is not Guid customer||customer==provider||decision is not ("granted" or "rejected"))return new(ConsentOutcome.Conflict);
        var account=await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a=>a.Id==customer&&a.Mobile==row.Mobile&&db.AccountRoles.Any(r=>r.AccountId==a.Id&&r.Role=="customer"),ct);
        if(account is null)return new(ConsentOutcome.NotFound);
        if(row.ConsentState==decision)return new(ConsentOutcome.Saved,row.Id);
        if(!row.DecideByProvider(customer,account.DisplayName,decision,clock.GetUtcNow()))return new(ConsentOutcome.Conflict);
        Event(row,provider,decision);
        var businessName=await db.Businesses.AsNoTracking().Where(b=>b.Id==business).Select(b=>b.Name).SingleAsync(ct);
        db.Notifications.Add(new Notification{Id=Guid.NewGuid(),RecipientAccountId=customer,BusinessId=business,
            SourceKey=$"relationship:{row.Id:N}:customer:{decision}",Kind="relationship_customer_"+decision,
            Message=$"درخواست عضویت شما در {businessName} {(decision=="granted"?"پذیرفته شد":"رد شد")}.",CreatedUtc=clock.GetUtcNow()});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(ConsentOutcome.Saved,row.Id,new(customer,provider));
    }

    private void Event(CustomerRelationship row,Guid actor,string state)=>db.ConsentEvents.Add(new ConsentEvent{Id=Guid.NewGuid(),BusinessId=row.BusinessId,
        CustomerRelationshipId=row.Id,ActorAccountId=actor,State=state,CreatedUtc=clock.GetUtcNow()});
}
