using Microsoft.EntityFrameworkCore;
using System.Globalization;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public enum WalletOutcome { Saved, NotFound, Invalid, Conflict, Insufficient }
public sealed record WalletResult(WalletOutcome Outcome, long? BalanceRial = null);
public sealed record WalletMovementView(Guid Id,long Sequence,string Kind,string AmountRial,string BalanceAfterRial,DateTimeOffset CreatedUtc);
public sealed record SmsDeliveryView(Guid Id,string LocalId,string State,string ChargeRial,string? ProviderMessageId,DateTimeOffset CreatedUtc,DateTimeOffset? LastStatusCheckUtc,int? LastStatusCode);
public sealed record WalletView(string BalanceRial,List<WalletMovementView> Entries,string AvailableRial,string ReservedRial,List<SmsDeliveryView> Deliveries);

/// <summary>Append-only SMS credit ledger. A credit must refer to an existing verified
/// gateway receipt; no caller-supplied credit amount or admin balance override exists.
/// No payment gateway or SMS sender is enabled by this implementation.</summary>
public sealed class SmsWallet(OperationsDbContext db,TenantScope tenant,TimeProvider clock)
{
    public async Task<WalletResult> CreditVerifiedPaymentAsync(Guid paymentId,CancellationToken ct)
    {
        var receipt=await db.VerifiedWalletPayments.AsNoTracking().SingleOrDefaultAsync(p=>p.Id==paymentId,ct);
        if(receipt is null)return new(WalletOutcome.NotFound);
        return await AppendAsync(receipt.BusinessId,paymentId,"credit",receipt.AmountRial,receipt.Id,ct);
    }

    // Internal wallet debit; every debit honors outstanding durable SMS holds.
    // There is intentionally no public debit or manual-credit endpoint.
    public Task<WalletResult> DebitAsync(Guid business,Guid operation,long amountRial,CancellationToken ct)=>
        AppendAsync(business,operation,"debit",amountRial,null,ct);

    private async Task<WalletResult> AppendAsync(Guid business,Guid source,string kind,long amount,Guid? receipt,CancellationToken ct)
    {
        if(source==Guid.Empty||amount<=0)return new(WalletOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var locked=await db.Businesses.FromSql($"SELECT * FROM pertime.businesses WHERE \"Id\"={business} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        if(locked.Count!=1)return new(WalletOutcome.NotFound);
        var result=await AppendUnderLockAsync(business,source,kind,amount,receipt,null,ct);
        if(result.Outcome==WalletOutcome.Saved){await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);}
        return result;
    }

    // Call only in the same transaction holding the business row lock.
    internal async Task<WalletResult> AppendUnderLockAsync(Guid business,Guid source,string kind,long amount,Guid? receipt,Guid? settlingDelivery,CancellationToken ct)
    {
        if(source==Guid.Empty||amount<=0)return new(WalletOutcome.Invalid);
        var replay=await db.SmsWalletEntries.AsNoTracking().SingleOrDefaultAsync(x=>x.BusinessId==business&&x.SourceId==source,ct);
        if(replay is not null)return replay.Kind==kind&&replay.AmountRial==amount&&replay.VerifiedPaymentId==receipt?new(WalletOutcome.Saved,replay.BalanceAfterRial):new(WalletOutcome.Conflict);
        var last=await db.SmsWalletEntries.AsNoTracking().Where(x=>x.BusinessId==business).OrderByDescending(x=>x.Sequence).FirstOrDefaultAsync(ct);
        var previous=last?.BalanceAfterRial??0;
        var reserved=await ReservedAsync(business,settlingDelivery,ct);
        if(kind=="debit"&&(reserved>previous||amount>previous-reserved))return new(WalletOutcome.Insufficient);
        long balance,sequence;
        try{balance=checked(kind=="credit"?previous+amount:previous-amount);sequence=checked((last?.Sequence??0)+1);}
        catch(OverflowException){return new(WalletOutcome.Invalid);}
        db.SmsWalletEntries.Add(new SmsWalletEntry{Id=Guid.NewGuid(),BusinessId=business,Sequence=sequence,Kind=kind,SourceId=source,
            VerifiedPaymentId=receipt,AmountRial=amount,BalanceAfterRial=balance,CreatedUtc=clock.GetUtcNow()});
        return new(WalletOutcome.Saved,balance);
    }
    internal Task<long> ReservedAsync(Guid business,Guid? exclude,CancellationToken ct) =>
        db.SmsDeliveries.AsNoTracking().Where(s=>s.BusinessId==business&&(s.State=="sending"||s.State=="unknown")&&s.Id!=exclude).SumAsync(s=>s.ChargeRial,ct);

    internal Task<long> BalanceAsync(Guid business,CancellationToken ct) =>
        db.SmsWalletEntries.AsNoTracking().Where(x=>x.BusinessId==business).OrderByDescending(x=>x.Sequence).Select(x=>x.BalanceAfterRial).FirstOrDefaultAsync(ct);

    public async Task<WalletView?> ReadAsync(Guid actor,Guid business,bool admin,int page,int size,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        var allowed=admin?await db.AccountRoles.AnyAsync(r=>r.AccountId==actor&&r.Role=="admin",ct)&&await db.Businesses.AnyAsync(b=>b.Id==business,ct)
            :await tenant.OwnedBusinesses(actor).AnyAsync(b=>b.Id==business,ct);
        if(!allowed)return null;
        var ledger=db.SmsWalletEntries.AsNoTracking().Where(x=>x.BusinessId==business).OrderByDescending(x=>x.Sequence);
        var balance=await ledger.Select(x=>x.BalanceAfterRial).FirstOrDefaultAsync(ct);
        var reserved=await ReservedAsync(business,null,ct);
        var entries=await ledger.Skip((page-1)*size).Take(size).ToListAsync(ct);
        var deliveries=await db.SmsDeliveries.AsNoTracking().Where(s=>s.BusinessId==business).OrderByDescending(s=>s.CreatedUtc).ThenBy(s=>s.Id).Take(50).ToListAsync(ct);
        await tx.CommitAsync(ct);return new(balance.ToString(CultureInfo.InvariantCulture),entries.Select(x=>new WalletMovementView(x.Id,x.Sequence,x.Kind,
            x.AmountRial.ToString(CultureInfo.InvariantCulture),x.BalanceAfterRial.ToString(CultureInfo.InvariantCulture),x.CreatedUtc)).ToList(),
            Math.Max(0,balance-reserved).ToString(CultureInfo.InvariantCulture),reserved.ToString(CultureInfo.InvariantCulture),deliveries.Select(s=>new SmsDeliveryView(s.Id,s.LocalId.ToString(CultureInfo.InvariantCulture),s.State,s.ChargeRial.ToString(CultureInfo.InvariantCulture),s.ProviderMessageId?.ToString(CultureInfo.InvariantCulture),s.CreatedUtc,s.LastStatusCheckUtc,s.LastStatusCode)).ToList());
    }
}
