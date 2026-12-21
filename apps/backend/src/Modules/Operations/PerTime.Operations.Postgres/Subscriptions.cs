using Microsoft.EntityFrameworkCore;
using Npgsql;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed record PlanInput(string Name,int DurationDays,long PriceRial,bool IsActive);
public sealed record PlanView(Guid Id,string Name,int DurationDays,long PriceRial,bool IsActive);
public sealed record SubscriptionView(Guid Id,Guid PlanId,string PlanName,int DurationDays,long PriceRial,DateTimeOffset StartsUtc,DateTimeOffset EndsUtc,string State,string Source);
public sealed record SubscriptionBusiness(Guid Id,string Name);
public enum SubscriptionOutcome { Saved, NotFound, Invalid, Conflict }
public sealed record SubscriptionResult(SubscriptionOutcome Outcome,Guid? Id=null);

/// <summary>Plan catalog and administrator-recorded entitlements. Prices are metadata only;
/// no charging, payment settlement, wallet credit or business access suspension is performed.</summary>
public sealed class Subscriptions(OperationsDbContext db,TenantScope tenant,TimeProvider clock)
{
    public Task<List<PlanView>> PlansAsync(bool activeOnly,CancellationToken ct)=>db.SubscriptionPlans.AsNoTracking()
        .Where(p=>!activeOnly||p.IsActive).OrderBy(p=>p.Name)
        .Select(p=>new PlanView(p.Id,p.Name,p.DurationDays,p.PriceRial,p.IsActive)).ToListAsync(ct);
    public async Task<List<SubscriptionBusiness>?> BusinessesAsync(Guid admin,CancellationToken ct)
    {
        if(!await IsAdmin(admin,ct))return null;
        return await db.Businesses.AsNoTracking().OrderBy(b=>b.Name).ThenBy(b=>b.Id).Select(b=>new SubscriptionBusiness(b.Id,b.Name)).ToListAsync(ct);
    }
    private Task<bool> IsAdmin(Guid account,CancellationToken ct)=>db.AccountRoles.AnyAsync(r=>r.AccountId==account&&r.Role=="admin",ct);
    public async Task<SubscriptionResult> SavePlanAsync(Guid admin,Guid? id,PlanInput input,CancellationToken ct)
    {
        if(!await IsAdmin(admin,ct))return new(SubscriptionOutcome.NotFound);
        var name=input.Name?.Trim();
        if(name is not {Length:>0 and <=120}||name.Any(char.IsControl)||input.DurationDays is <1 or >3650||input.PriceRial<0)
            return new(SubscriptionOutcome.Invalid);
        var now=clock.GetUtcNow();
        var plan=id is null?new SubscriptionPlan{Id=Guid.NewGuid(),CreatedUtc=now}:await db.SubscriptionPlans.SingleOrDefaultAsync(p=>p.Id==id,ct);
        if(plan is null)return new(SubscriptionOutcome.NotFound);
        plan.Name=name;plan.DurationDays=input.DurationDays;plan.PriceRial=input.PriceRial;plan.IsActive=input.IsActive;plan.UpdatedUtc=now;
        if(id is null)db.SubscriptionPlans.Add(plan);
        try{await db.SaveChangesAsync(ct);}
        catch(DbUpdateException e) when(e.InnerException is PostgresException {SqlState:PostgresErrorCodes.UniqueViolation})
        {return new(SubscriptionOutcome.Conflict);}
        return new(SubscriptionOutcome.Saved,plan.Id);
    }

    public async Task<SubscriptionResult> GrantAsync(Guid admin,Guid business,Guid planId,Guid requestId,CancellationToken ct)
    {
        if(requestId==Guid.Empty)return new(SubscriptionOutcome.Invalid);
        if(!await IsAdmin(admin,ct))return new(SubscriptionOutcome.NotFound);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var businesses=await db.Businesses.FromSql($"SELECT * FROM pertime.businesses WHERE \"Id\"={business} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        if(businesses.Count!=1)return new(SubscriptionOutcome.NotFound);
        var replay=await db.BusinessSubscriptions.AsNoTracking().SingleOrDefaultAsync(r=>r.BusinessId==business&&r.RequestId==requestId,ct);
        if(replay is not null)return replay.PlanId==planId&&replay.VerifiedPaymentIntentId==null?new(SubscriptionOutcome.Saved,replay.Id):new(SubscriptionOutcome.Conflict);
        var plan=await db.SubscriptionPlans.AsNoTracking().SingleOrDefaultAsync(p=>p.Id==planId&&p.IsActive,ct);
        if(plan is null)return new(SubscriptionOutcome.NotFound);
        var now=clock.GetUtcNow();
        var latest=await db.BusinessSubscriptions.AsNoTracking().Where(s=>s.BusinessId==business&&s.EndsUtc>now).MaxAsync(s=>(DateTimeOffset?)s.EndsUtc,ct);
        var starts=latest??now;
        if(starts.Year>9999-10)return new(SubscriptionOutcome.Invalid);
        var row=new BusinessSubscription{Id=Guid.NewGuid(),BusinessId=business,PlanId=plan.Id,PlanName=plan.Name,DurationDays=plan.DurationDays,PriceRial=plan.PriceRial,
            StartsUtc=starts,EndsUtc=starts.AddDays(plan.DurationDays),GrantedByAccountId=admin,RequestId=requestId,CreatedUtc=now};
        db.BusinessSubscriptions.Add(row);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(SubscriptionOutcome.Saved,row.Id);
    }

    public async Task<List<SubscriptionView>?> HistoryAsync(Guid actor,Guid business,bool admin,CancellationToken ct)
    {
        var allowed=admin?await IsAdmin(actor,ct)&&await db.Businesses.AnyAsync(b=>b.Id==business,ct):await tenant.OwnedBusinesses(actor).AnyAsync(b=>b.Id==business,ct);
        if(!allowed)return null;
        var now=clock.GetUtcNow();
        return await db.BusinessSubscriptions.AsNoTracking().Where(s=>s.BusinessId==business).OrderByDescending(s=>s.StartsUtc)
            .Select(s=>new SubscriptionView(s.Id,s.PlanId,s.PlanName,s.DurationDays,s.PriceRial,s.StartsUtc,s.EndsUtc,
                s.StartsUtc>now?"scheduled":s.EndsUtc<=now?"expired":"active",s.VerifiedPaymentIntentId==null?"admin-entitlement":"verified-payment")).ToListAsync(ct);
    }
}
