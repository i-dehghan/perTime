using Microsoft.EntityFrameworkCore;
using System.Globalization;
using Npgsql;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public enum PaymentOutcome { Saved, NotFound, Invalid, Conflict, Unverified }
public sealed record PaymentResult(PaymentOutcome Outcome,Guid? Id=null);
public sealed record PaymentIntentView(Guid Id,string Purpose,string Gateway,string AmountRial,string State,DateTimeOffset CreatedUtc,DateTimeOffset? SettledUtc,DateTimeOffset? FailedUtc);
public sealed record PaymentVerification(string Gateway,string Authority,string Reference,long AmountRial,string Currency);
/// <summary>Implemented by a separately configured trusted payment provider. Only a
/// server-to-server verification result is accepted; browser redirect data is never proof.</summary>
public interface IPaymentVerifier
{
    Task<PaymentVerification?> VerifyAsync(string authority,CancellationToken ct);
}

/// <summary>Provider-neutral payment intent and transactional settlement. No external
/// gateway is registered, no public initiation/verification endpoints until approved
/// merchant contract and provider adapter exist.</summary>
public sealed class PaymentSettlement(OperationsDbContext db,TenantScope tenant,BookingEngine locks,SmsWallet wallet,TimeProvider clock)
{
    public Task<PaymentResult> CreateWalletIntentAsync(Guid owner,Guid business,Guid request,string gateway,long approvedAmountRial,CancellationToken ct)=>
        CreateAsync(owner,business,request,gateway,approvedAmountRial,null,ct);
    public Task<PaymentResult> CreateSubscriptionIntentAsync(Guid owner,Guid business,Guid request,string gateway,Guid planId,CancellationToken ct)=>
        CreateAsync(owner,business,request,gateway,null,planId,ct);
    private static bool Valid(string? value,int max)=>value is {Length:>0}&&value.Length<=max&&!value.Any(char.IsControl)&&value==value.Trim();

    private async Task<PaymentResult> CreateAsync(Guid owner,Guid business,Guid request,string gateway,long? amount,Guid? planId,CancellationToken ct)
    {
        if(request==Guid.Empty||!Valid(gateway,80)||amount is <=0||planId==Guid.Empty||(amount is null)==(planId is null))
            return new(PaymentOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(await locks.LockBusiness(business,ct) is null||!await tenant.OwnedBusinesses(owner).AnyAsync(b=>b.Id==business,ct))return new(PaymentOutcome.NotFound);
        var replay=await db.PaymentIntents.AsNoTracking().SingleOrDefaultAsync(p=>p.BusinessId==business&&p.RequestId==request,ct);
        if(replay is not null)return replay.OwnerAccountId==owner&&replay.Gateway==gateway&&replay.PlanId==planId&&
            (amount is null||replay.AmountRial==amount)?new(PaymentOutcome.Saved,replay.Id):new(PaymentOutcome.Conflict);
        var plan=planId is null?null:await db.SubscriptionPlans.AsNoTracking().SingleOrDefaultAsync(p=>p.Id==planId&&p.IsActive,ct);
        if(planId!=null&&plan is null)return new(PaymentOutcome.NotFound);
        var exactAmount=amount??plan!.PriceRial;
        if(exactAmount<=0)return new(PaymentOutcome.Invalid);
        var row=new PaymentIntent{Id=Guid.NewGuid(),BusinessId=business,OwnerAccountId=owner,RequestId=request,Gateway=gateway,
            Purpose=planId==null?"wallet":"subscription",AmountRial=exactAmount,PlanId=planId,PlanName=plan?.Name,DurationDays=plan?.DurationDays,
            CreatedUtc=clock.GetUtcNow()};
        db.PaymentIntents.Add(row);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(PaymentOutcome.Saved,row.Id);
    }

    /// <summary>Call ONLY after a trusted gateway initiation returns its authority.</summary>
    public async Task<PaymentOutcome> BindGatewayAuthorityAsync(Guid owner,Guid intentId,string authority,CancellationToken ct)
    {
        if(!Valid(authority,200))return PaymentOutcome.Invalid;
        var existing=await db.PaymentIntents.AsNoTracking().SingleOrDefaultAsync(p=>p.Id==intentId&&p.OwnerAccountId==owner,ct);
        if(existing is null)return PaymentOutcome.NotFound;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(await locks.LockBusiness(existing.BusinessId,ct) is null||!await tenant.OwnedBusinesses(owner).AnyAsync(b=>b.Id==existing.BusinessId,ct))return PaymentOutcome.NotFound;
        var row=await db.PaymentIntents.SingleAsync(p=>p.Id==intentId,ct);await db.Entry(row).ReloadAsync(ct);
        if(row.Authority!=null)return row.Authority==authority?PaymentOutcome.Saved:PaymentOutcome.Conflict;
        if(await db.PaymentIntents.AnyAsync(p=>p.Gateway==row.Gateway&&p.Authority==authority&&p.Id!=row.Id,ct))return PaymentOutcome.Conflict;
        row.Authority=authority;row.State="bound";
        try{await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);}
        catch(DbUpdateException e) when(e.InnerException is PostgresException {SqlState:PostgresErrorCodes.UniqueViolation}){return PaymentOutcome.Conflict;}
        return PaymentOutcome.Saved;
    }

    public async Task<PaymentOutcome> VerifyAndSettleAsync(Guid intentId,IPaymentVerifier trustedVerifier,CancellationToken ct)
    {
        var existing=await db.PaymentIntents.AsNoTracking().SingleOrDefaultAsync(p=>p.Id==intentId,ct);
        if(existing is null)return PaymentOutcome.NotFound;
        if(existing.State=="settled")return PaymentOutcome.Saved;
        if(existing.Authority is null||existing.State!="bound")return PaymentOutcome.Unverified;
        // External verification is outside the database lock. Unknown/error remains bound.
        var verified=await trustedVerifier.VerifyAsync(existing.Authority,ct);
        if(verified is null||verified.Gateway!=existing.Gateway||verified.Authority!=existing.Authority||
            verified.AmountRial!=existing.AmountRial||verified.Currency!="IRR"||!Valid(verified.Reference,200))return PaymentOutcome.Unverified;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(await locks.LockBusiness(existing.BusinessId,ct) is null)return PaymentOutcome.NotFound;
        var row=await db.PaymentIntents.SingleAsync(p=>p.Id==intentId,ct);await db.Entry(row).ReloadAsync(ct);
        if(row.State=="settled")return row.VerifiedReference==verified.Reference?PaymentOutcome.Saved:PaymentOutcome.Conflict;
        if(row.State!="bound"||row.Authority!=verified.Authority||row.AmountRial!=verified.AmountRial||row.Gateway!=verified.Gateway)return PaymentOutcome.Unverified;
        if(await db.PaymentIntents.AnyAsync(p=>p.Gateway==verified.Gateway&&p.VerifiedReference==verified.Reference&&p.Id!=row.Id,ct)||
           await db.VerifiedWalletPayments.AnyAsync(p=>p.Gateway==verified.Gateway&&p.Reference==verified.Reference,ct))return PaymentOutcome.Conflict;
        var now=clock.GetUtcNow();
        if(row.Purpose=="wallet")
        {
            db.VerifiedWalletPayments.Add(new VerifiedWalletPayment{Id=row.Id,BusinessId=row.BusinessId,Gateway=verified.Gateway,
                Reference=verified.Reference,AmountRial=verified.AmountRial,VerifiedUtc=now});
            var credit=await wallet.AppendUnderLockAsync(row.BusinessId,row.Id,"credit",row.AmountRial,row.Id,null,ct);
            if(credit.Outcome!=WalletOutcome.Saved)return PaymentOutcome.Conflict;
        }
        else
        {
            if(row.PlanId is not { } plan||row.DurationDays is not { } days||row.PlanName is null)return PaymentOutcome.Invalid;
            var latest=await db.BusinessSubscriptions.AsNoTracking().Where(s=>s.BusinessId==row.BusinessId&&s.EndsUtc>now).MaxAsync(s=>(DateTimeOffset?)s.EndsUtc,ct);
            var starts=latest??now;
            if(starts.Year>9989)return PaymentOutcome.Invalid;
            // Payment intent is the audited source; purchaser is the initiating actor,
            // not an administrator falsely recorded as granting the entitlement.
            db.BusinessSubscriptions.Add(new BusinessSubscription{Id=Guid.NewGuid(),BusinessId=row.BusinessId,PlanId=plan,PlanName=row.PlanName,
                DurationDays=days,PriceRial=row.AmountRial,StartsUtc=starts,EndsUtc=starts.AddDays(days),GrantedByAccountId=row.OwnerAccountId,
                RequestId=row.Id,VerifiedPaymentIntentId=row.Id,CreatedUtc=now});
        }
        row.State="settled";row.VerifiedReference=verified.Reference;row.SettledUtc=now;
        try{await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);}
        catch(DbUpdateException e) when(e.InnerException is PostgresException {SqlState:PostgresErrorCodes.UniqueViolation}){return PaymentOutcome.Conflict;}
        return PaymentOutcome.Saved;
    }
    public async Task<List<PaymentIntentView>?> HistoryAsync(Guid actor,Guid business,bool admin,int page,int size,CancellationToken ct)
    {
        if(page is <1 or >10000||size is <1 or >100)return null;
        var allowed=admin?await db.AccountRoles.AnyAsync(r=>r.AccountId==actor&&r.Role=="admin",ct)&&await db.Businesses.AnyAsync(b=>b.Id==business,ct)
            :await tenant.OwnedBusinesses(actor).AnyAsync(b=>b.Id==business,ct);
        if(!allowed)return null;
        var values=await db.PaymentIntents.AsNoTracking().Where(p=>p.BusinessId==business).OrderByDescending(p=>p.CreatedUtc).ThenBy(p=>p.Id).Skip((page-1)*size).Take(size).Select(p=>new{p.Id,p.Purpose,p.Gateway,p.AmountRial,p.State,p.CreatedUtc,p.SettledUtc,p.FailedUtc}).ToListAsync(ct);
        return values.Select(p=>new PaymentIntentView(p.Id,p.Purpose,p.Gateway,p.AmountRial.ToString(CultureInfo.InvariantCulture),p.State,p.CreatedUtc,p.SettledUtc,p.FailedUtc)).ToList();
    }

}
