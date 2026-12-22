using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace PerTime.Operations.Postgres;

public sealed record AdminFundingTotal(string Gateway,string Purpose,long Count,string AmountRial);
public sealed record AdminSmsState(string State,long Count);
public sealed record AdminSmsReportRow(Guid Id,string Business,string State,string ChargeRial,DateTimeOffset CreatedUtc,DateTimeOffset? CompletedUtc,int? LastStatusCode);
public sealed record AdminFinancialReport(string From,string Through,DateTimeOffset AsOfUtc,
    string WalletBalanceRial,string ReservedRial,string AvailableRial,string SmsSettledRial,string? CurrentTariffRial,
    List<AdminFundingTotal> VerifiedFunding,List<AdminSmsState> SmsStates,long SmsAttemptCount,
    List<AdminSmsReportRow> SmsRows,int Page,int Size);

/// <summary>Read-only accounting projections: wallet deposits are liabilities, not income;
/// SMS charges are ledger debits, not provider cost or proof of handset delivery.
/// Group verified funding by gateway so isolated sandbox receipts stay explicit.</summary>
public sealed class AdminFinancialReports(OperationsDbContext db,TimeProvider clock)
{
    private static readonly TimeZoneInfo Zone=TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");
    private static string Money(decimal amount)=>amount.ToString("0",CultureInfo.InvariantCulture);
    private static string Iso(DateOnly day)=>day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    private static DateTimeOffset Boundary(DateOnly day)=>TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue),Zone);

    public async Task<AdminFinancialReport?> ReadAsync(Guid actor,int days,int page,int size,CancellationToken ct)
    {
        if(days is not (7 or 30 or 90)||page is <1 or >10000||size is <1 or >100)throw new ArgumentOutOfRangeException(nameof(days));
        if(!await db.AccountRoles.AsNoTracking().AnyAsync(r=>r.AccountId==actor&&r.Role=="admin",ct))return null;
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
        var now=clock.GetUtcNow();
        var today=DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now,Zone).DateTime);
        var first=today.AddDays(1-days);
        var start=Boundary(first);var end=Boundary(today.AddDays(1));
        var entries=db.SmsWalletEntries.AsNoTracking();
        var deliveries=db.SmsDeliveries.AsNoTracking();
        var balance=await entries.SumAsync(e=>e.Kind=="credit"?(decimal)e.AmountRial:-(decimal)e.AmountRial,ct);
        var reserved=await deliveries.Where(d=>d.State=="sending"||d.State=="unknown").SumAsync(d=>(decimal)d.ChargeRial,ct);
        var funding=await (from e in entries
            join receipt in db.VerifiedWalletPayments.AsNoTracking() on e.VerifiedPaymentId equals (Guid?)receipt.Id
            where e.Kind=="credit"&&e.CreatedUtc>=start&&e.CreatedUtc<end
            group e by receipt.Gateway into g
            orderby g.Key
            select new { Gateway=g.Key,Count=g.LongCount(),Total=g.Sum(e=>(decimal)e.AmountRial) }).ToListAsync(ct);
        var subscriptions=await (from p in db.PaymentIntents.AsNoTracking()
            join s in db.BusinessSubscriptions.AsNoTracking() on (Guid?)p.Id equals s.VerifiedPaymentIntentId
            where p.Purpose=="subscription"&&p.State=="settled"&&p.SettledUtc>=start&&p.SettledUtc<end
            group p by p.Gateway into g
            orderby g.Key
            select new {Gateway=g.Key,Count=g.LongCount(),Total=g.Sum(p=>(decimal)p.AmountRial)}).ToListAsync(ct);
        var charges=await (from e in entries
            join d in deliveries on new {e.BusinessId,Id=e.SourceId} equals new {d.BusinessId,d.Id}
            where e.Kind=="debit"&&d.State=="accepted"&&e.CreatedUtc>=start&&e.CreatedUtc<end
            select (decimal)e.AmountRial).SumAsync(ct);
        var attempts=deliveries.Where(d=>d.CreatedUtc>=start&&d.CreatedUtc<end);
        var statuses=await attempts.GroupBy(d=>d.State).OrderBy(g=>g.Key).Select(g=>new AdminSmsState(g.Key,g.LongCount())).ToListAsync(ct);
        var rows=await (from d in attempts
            join b in db.Businesses.AsNoTracking() on d.BusinessId equals b.Id
            orderby d.CreatedUtc descending,d.Id
            select new{d.Id,Business=b.Name,d.State,d.ChargeRial,d.CreatedUtc,d.CompletedUtc,d.LastStatusCode})
            .Skip((page-1)*size).Take(size).ToListAsync(ct);
        var allFunding=funding.Select(x=>new AdminFundingTotal(x.Gateway,"wallet",x.Count,Money(x.Total)))
            .Concat(subscriptions.Select(x=>new AdminFundingTotal(x.Gateway,"subscription",x.Count,Money(x.Total)))).ToList();
        var tariff=await db.SmsTariffRevisions.AsNoTracking().OrderByDescending(t=>t.Id).Select(t=>(long?)t.AmountRial).FirstOrDefaultAsync(ct);
        await tx.CommitAsync(ct);
        return new(Iso(first),Iso(today),now,Money(balance),Money(reserved),Money(balance-reserved),Money(charges),
            tariff is null?null:Money(tariff.Value),allFunding,statuses,statuses.Sum(x=>x.Count),
            rows.Select(r=>new AdminSmsReportRow(r.Id,r.Business,r.State,Money(r.ChargeRial),r.CreatedUtc,r.CompletedUtc,r.LastStatusCode)).ToList(),
            page,size);
    }
}
