using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed record SandboxCheckout(Guid IntentId,Guid BusinessId,string BusinessName,string Purpose,string AmountRial,string? PlanName,
    string State,string GatewayState,string? Reference);

/// <summary>Registers a synthetic receipt only by the explicitly enabled sandbox
/// server. The payment core independently verifies that receipt, never browser
/// return parameters. Neither this service nor its endpoints are registered in Production.</summary>
public sealed class SandboxPayments(OperationsDbContext db,TenantScope tenant,BookingEngine locks,
    PaymentSettlement payments,TimeProvider clock)
{
    public const string Gateway="pertime-sandbox";

    public async Task<PaymentResult> InitiateAsync(Guid actor,Guid business,Guid request,string? purpose,string? amountRial,Guid? plan,CancellationToken ct)
    {
        PaymentResult created;
        if(purpose=="wallet"&&plan is null&&long.TryParse(amountRial,NumberStyles.None,CultureInfo.InvariantCulture,out var amount)&&amount>0)
            created=await payments.CreateWalletIntentAsync(actor,business,request,Gateway,amount,ct);
        else if(purpose=="subscription"&&amountRial is null&&plan is Guid planId)
            created=await payments.CreateSubscriptionIntentAsync(actor,business,request,Gateway,planId,ct);
        else return new(PaymentOutcome.Invalid);
        if(created.Outcome!=PaymentOutcome.Saved||created.Id is not Guid id)return created;
        var authority="test-"+id.ToString("N");
        var bound=await payments.BindGatewayAuthorityAsync(actor,id,authority,ct);
        if(bound!=PaymentOutcome.Saved)return new(bound);
        var intent=await db.PaymentIntents.AsNoTracking().SingleAsync(p=>p.Id==id,ct);
        // Durable, idempotent sandbox initiation. The authority/amount come from
        // the owner-scoped immutable intent, not a browser-supplied receipt.
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO pertime.sandbox_gateway_transactions ("PaymentIntentId","Authority","AmountRial","State","CreatedUtc")
            VALUES ({id},{authority},{intent.AmountRial},'pending',{intent.CreatedUtc})
            ON CONFLICT ("PaymentIntentId") DO NOTHING
            """,ct);
        return new(PaymentOutcome.Saved,id);
    }

    public async Task<SandboxCheckout?> CheckoutAsync(Guid actor,Guid id,CancellationToken ct)
    {
        var row=await (from p in db.PaymentIntents.AsNoTracking()
            join s in db.SandboxGatewayTransactions.AsNoTracking() on p.Id equals s.PaymentIntentId
            join b in tenant.OwnedBusinesses(actor) on p.BusinessId equals b.Id
            where p.Id==id&&p.OwnerAccountId==actor&&p.Gateway==Gateway
            select new {p.Id,p.BusinessId,b.Name,p.Purpose,p.AmountRial,p.PlanName,p.State,GatewayState=s.State,s.Reference}).SingleOrDefaultAsync(ct);
        return row is null?null:new(row.Id,row.BusinessId,row.Name,row.Purpose,row.AmountRial.ToString(CultureInfo.InvariantCulture),
            row.PlanName,row.State,row.GatewayState,row.Reference);
    }

    public async Task<PaymentOutcome> DecideAsync(Guid actor,Guid id,string? decision,CancellationToken ct)
    {
        if(decision is not ("paid" or "failed"))return PaymentOutcome.Invalid;
        var existing=await CheckoutAsync(actor,id,ct);
        if(existing is null)return PaymentOutcome.NotFound;
        await using(var tx=await db.Database.BeginTransactionAsync(ct))
        {
            if(await locks.LockBusiness(existing.BusinessId,ct) is null||
                !await tenant.OwnedBusinesses(actor).AnyAsync(b=>b.Id==existing.BusinessId,ct))return PaymentOutcome.NotFound;
            var intent=await db.PaymentIntents.SingleAsync(p=>p.Id==id,ct);await db.Entry(intent).ReloadAsync(ct);
            var gateway=await db.SandboxGatewayTransactions.SingleAsync(p=>p.PaymentIntentId==id,ct);await db.Entry(gateway).ReloadAsync(ct);
            if(intent.OwnerAccountId!=actor||intent.Gateway!=Gateway||intent.Authority!=gateway.Authority||intent.AmountRial!=gateway.AmountRial)
                return PaymentOutcome.Conflict;
            // A first terminal gateway decision wins. Failed cannot later be paid.
            if(gateway.State!="pending"&&gateway.State!=decision)return PaymentOutcome.Conflict;
            if(gateway.State=="pending")
            {
                if(intent.State!="bound")return PaymentOutcome.Conflict;
                var now=clock.GetUtcNow();
                gateway.State=decision;gateway.DecidedUtc=now;
                if(decision=="paid")gateway.Reference="test-ref-"+id.ToString("N");
                else {intent.State="failed";intent.FailedUtc=now;}
                await db.SaveChangesAsync(ct);
            }
            await tx.CommitAsync(ct);
        }
        // Separate server-side verifier; the paid decision is durable. A retry
        // after a crashed settlement uses the same reference exactly once.
        return decision=="failed"?PaymentOutcome.Saved:
            await payments.VerifyAndSettleAsync(id,new SandboxVerifier(db),ct);
    }

    private sealed class SandboxVerifier(OperationsDbContext db):IPaymentVerifier
    {
        public Task<PaymentVerification?> VerifyAsync(string authority,CancellationToken ct)=>
            (from s in db.SandboxGatewayTransactions.AsNoTracking()
             join p in db.PaymentIntents.AsNoTracking() on s.PaymentIntentId equals p.Id
             where s.Authority==authority&&s.State=="paid"&&s.Reference!=null&&p.Gateway==Gateway&&p.Authority==authority
             select new PaymentVerification(Gateway,s.Authority,s.Reference!,s.AmountRial,"IRR")).SingleOrDefaultAsync(ct);
    }
}
