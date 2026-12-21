using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed record SmsClaim(Guid Id,long LocalId,string Mobile,string Message);
public sealed record SmsStatusClaim(Guid Id,long LocalId,DateTimeOffset CheckedUtc);
public sealed record SmsStatusObservation(long LocalId,int StatusCode,long? ProviderMessageId);
public enum SmsReconciliationOutcome { Settled, Unconfirmed, Conflict }

/// <summary>Durable claim and reservation before external I/O. Confirmed provider acceptance
/// settles exactly once; uncertain/crashed sends hold funds and require reconciliation.
/// No public API exposes these operations; no automatic retry after claim.</summary>
public sealed class SmsOutbox(OperationsDbContext db,BookingEngine locks,RecurringDueQueries dues,SmsWallet wallet,TimeProvider clock)
{
    public Task<List<Guid>> CandidatesAsync(DateTimeOffset cutover, Guid afterId,int limit,CancellationToken ct) =>
        db.Notifications.AsNoTracking().Where(n=>n.Kind=="recurring_due"&&n.BusinessId!=null&&n.CreatedUtc>=cutover&&
            n.Id.CompareTo(afterId)>0&&!db.SmsDeliveries.Any(s=>s.NotificationId==n.Id))
        .OrderBy(n=>n.Id).Select(n=>n.Id).Take(limit).ToListAsync(ct);

    public async Task<SmsClaim?> ClaimAsync(Guid notificationId,DateTimeOffset cutover,CancellationToken ct)
    {
        var notification=await db.Notifications.AsNoTracking().SingleOrDefaultAsync(n=>n.Id==notificationId&&n.Kind=="recurring_due"&&n.CreatedUtc>=cutover,ct);
        if(notification?.BusinessId is not { } businessId)return null;
        var account=notification.RecipientAccountId;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await locks.LockAccount(account,ct);
        if(await locks.LockBusiness(businessId,ct) is null)return null;
        var relation=await locks.LockRelationship(account,businessId,ct);
        if(relation is null||await db.SmsDeliveries.AnyAsync(s=>s.NotificationId==notification.Id,ct)||
           !await db.ReminderPreferences.AsNoTracking().AnyAsync(p=>p.CustomerRelationshipId==relation.Id&&p.Enabled&&p.SmsEnabled,ct))return null;

        var parts=notification.SourceKey.Split(':');
        if(parts.Length!=3||parts[0]!="recurring"||!Guid.TryParseExact(parts[1],"N",out var visitId)||
           !DateOnly.TryParseExact(parts[2],"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var dueDate))return null;
        var due=await dues.ForCustomerVisit(account,businessId,visitId,ct);
        var today=DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(),TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran")).DateTime);
        if(due is null||due.RelationshipId!=relation.Id||due.EffectiveDue!=dueDate||
           !due.RemindersEnabled||due.LeadDays is not { } lead||dueDate<today||dueDate.DayNumber-today.DayNumber>lead)return null;
        // Activation requires an approved single-message tariff; conservatively skip long
        // Unicode messages rather than incurring an unapproved multipart charge.
        if(notification.Message.Length is <1 or >70||notification.Message.Any(char.IsSurrogate))return null;
        var mobile=await db.Accounts.AsNoTracking().Where(a=>a.Id==account).Select(a=>a.Mobile).SingleAsync(ct);
        var tariff=await db.SmsTariffRevisions.AsNoTracking().OrderByDescending(t=>t.Id).FirstOrDefaultAsync(ct);
        if(tariff is null)return null;
        var chargeRial=tariff.AmountRial;
        // A sandbox payment is never funding for a real SMS, even if an isolated database was misconfigured.
        if(await db.VerifiedWalletPayments.AnyAsync(p=>p.BusinessId==businessId&&p.Gateway==SandboxPayments.Gateway,ct))return null;
        var balance=await wallet.BalanceAsync(businessId,ct);var reserved=await wallet.ReservedAsync(businessId,null,ct);
        if(reserved>balance||chargeRial>balance-reserved)return null;
        var row=new SmsDelivery{Id=Guid.NewGuid(),NotificationId=notification.Id,BusinessId=businessId,RecipientAccountId=account,
            ChargeRial=chargeRial,TariffRevisionId=tariff.Id,State="sending",CreatedUtc=clock.GetUtcNow()};
        db.SmsDeliveries.Add(row);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return new(row.Id,row.LocalId,mobile,notification.Message);
    }

    public async Task MarkUnknownAsync(Guid id,CancellationToken ct)
    {
        // Never changes the reservation. A process crash leaves 'sending', which is also held.
        await db.SmsDeliveries.Where(s=>s.Id==id&&s.State=="sending").ExecuteUpdateAsync(set=>set.SetProperty(s=>s.State,"unknown"),ct);
    }

    private IQueryable<SmsDelivery> StatusCandidates(DateTimeOffset cutover,DateTimeOffset now,TimeSpan interval)
    {
        var minimum=now.AddHours(-12)>cutover?now.AddHours(-12):cutover;
        return db.SmsDeliveries.Where(s=>(s.State=="sending"||s.State=="unknown")&&s.CreatedUtc>minimum&&
            s.CreatedUtc<=now.AddMinutes(-2)&&(s.LastStatusCheckUtc==null||s.LastStatusCheckUtc<=now-interval));
    }

    public Task<List<Guid>> StatusCandidatesAsync(DateTimeOffset cutover,TimeSpan interval,CancellationToken ct)=>
        StatusCandidates(cutover,clock.GetUtcNow(),interval).AsNoTracking()
            .OrderBy(s=>s.LastStatusCheckUtc.HasValue).ThenBy(s=>s.LastStatusCheckUtc).ThenBy(s=>s.LocalId)
            .Select(s=>s.Id).Take(100).ToListAsync(ct);

    public async Task<SmsStatusClaim?> ClaimStatusAsync(Guid id,DateTimeOffset cutover,TimeSpan interval,CancellationToken ct)
    {
        // Persist the lookup claim before I/O, even across instances or crash.
        var now=clock.GetUtcNow();
        if(interval<TimeSpan.FromMinutes(1))return null;
        // PostgreSQL timestamptz precision is microseconds; compare persisted exact value.
        now=new DateTimeOffset(now.Ticks-now.Ticks%10,TimeSpan.Zero);
        var count=await StatusCandidates(cutover,now,interval).Where(s=>s.Id==id)
            .ExecuteUpdateAsync(set=>set.SetProperty(s=>s.LastStatusCheckUtc,now).SetProperty(s=>s.LastStatusCode,(int?)null),ct);
        if(count!=1)return null;
        return await db.SmsDeliveries.AsNoTracking().Where(s=>s.Id==id&&s.LastStatusCheckUtc==now)
            .Select(s=>new SmsStatusClaim(s.Id,s.LocalId,now)).SingleOrDefaultAsync(ct);
    }

    public async Task<SmsReconciliationOutcome> CompleteStatusAsync(SmsStatusClaim claim,SmsStatusObservation observation,CancellationToken ct)
    {
        if(observation.LocalId!=claim.LocalId||observation.StatusCode is <0 or >1000)return SmsReconciliationOutcome.Conflict;
        // Official Kavenegar states 4/5 (sent to telecom) and 10 (delivered).
        // Even positive IDs for queued, failed, canceled, unknown or undelivered
        // messages do not prove enough for an automatic reconciliation debit.
        if(observation.StatusCode is 4 or 5 or 10 && observation.ProviderMessageId is >0)
        {
            var result=await AcceptCoreAsync(claim.Id,observation.ProviderMessageId.Value,claim,observation.StatusCode,ct);
            return result==WalletOutcome.Saved?SmsReconciliationOutcome.Settled:SmsReconciliationOutcome.Conflict;
        }
        var count=await db.SmsDeliveries.Where(s=>s.Id==claim.Id&&s.LocalId==claim.LocalId&&s.LastStatusCheckUtc==claim.CheckedUtc&&s.LastStatusCode==null&&
                (s.State=="sending"||s.State=="unknown"))
            .ExecuteUpdateAsync(set=>set.SetProperty(s=>s.LastStatusCode,observation.StatusCode),ct);
        return count==1?SmsReconciliationOutcome.Unconfirmed:SmsReconciliationOutcome.Conflict;
    }

    public Task<WalletOutcome> AcceptAsync(Guid id,long providerId,CancellationToken ct)=>
        AcceptCoreAsync(id,providerId,null,null,ct);

    private async Task<WalletOutcome> AcceptCoreAsync(Guid id,long providerId,SmsStatusClaim? proof,int? statusCode,CancellationToken ct)
    {
        if(providerId<=0)return WalletOutcome.Invalid;
        var current=await db.SmsDeliveries.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==id,ct);
        if(current is null)return WalletOutcome.NotFound;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(await locks.LockBusiness(current.BusinessId,ct) is null)return WalletOutcome.NotFound;
        var row=await db.SmsDeliveries.SingleAsync(s=>s.Id==id,ct);
        // Tracked rows can be stale if a different worker has already settled; reload under lock.
        await db.Entry(row).ReloadAsync(ct);
        if(row.State=="accepted")return row.ProviderMessageId==providerId?WalletOutcome.Saved:WalletOutcome.Conflict;
        if(proof is not null&&(row.LocalId!=proof.LocalId||row.LastStatusCheckUtc!=proof.CheckedUtc||row.LastStatusCode!=null))return WalletOutcome.Conflict;
        if(await db.SmsDeliveries.AnyAsync(s=>s.ProviderMessageId==providerId&&s.Id!=id,ct))return WalletOutcome.Conflict;
        var result=await wallet.AppendUnderLockAsync(row.BusinessId,row.Id,"debit",row.ChargeRial,null,row.Id,ct);
        if(result.Outcome!=WalletOutcome.Saved)return result.Outcome;
        row.State="accepted";row.ProviderMessageId=providerId;row.CompletedUtc=clock.GetUtcNow();
        if(proof is not null)row.LastStatusCode=statusCode;
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return WalletOutcome.Saved;
    }
}
