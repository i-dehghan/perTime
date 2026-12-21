using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed record SmsClaim(Guid Id,long LocalId,string Mobile,string Message);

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

    public async Task<WalletOutcome> AcceptAsync(Guid id,long providerId,CancellationToken ct)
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
        if(await db.SmsDeliveries.AnyAsync(s=>s.ProviderMessageId==providerId&&s.Id!=id,ct))return WalletOutcome.Conflict;
        var result=await wallet.AppendUnderLockAsync(row.BusinessId,row.Id,"debit",row.ChargeRial,null,row.Id,ct);
        if(result.Outcome!=WalletOutcome.Saved)return result.Outcome;
        row.State="accepted";row.ProviderMessageId=providerId;row.CompletedUtc=clock.GetUtcNow();
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return WalletOutcome.Saved;
    }
}
