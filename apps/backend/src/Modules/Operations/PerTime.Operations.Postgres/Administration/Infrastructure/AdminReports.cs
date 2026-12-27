using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace PerTime.Operations.Postgres;

public sealed record AdminReportRow(Guid Id,string Name,string Detail,string Status,string Date,string? RecurrenceUnit=null);
public sealed record AdminSeriesDay(string Date,int Visits,int Bookings);
public sealed record AdminCount(string Label,int Total);
public sealed record AdminSummary(int Customers,int Businesses,int Visits,int Bookings,List<AdminSeriesDay> Series,
    List<AdminCount> Statuses,List<AdminCount> Cities,List<AdminReportRow> Recent);

/// <summary>Actual central operational reporting with no synthetic metrics and no provider
/// private notes or message bodies in administrative list projections.</summary>
public sealed class AdminReports(OperationsDbContext db,TimeProvider clock)
{
    private static readonly TimeZoneInfo Zone=TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");
    private static string Iso(DateOnly day)=>day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    private static string Iso(DateTimeOffset utc)=>Iso(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utc,Zone).DateTime));
    private Task<bool> IsAdmin(Guid actor,CancellationToken ct)=>db.AccountRoles.AnyAsync(r=>r.AccountId==actor&&r.Role=="admin",ct);
    public async Task<AdminSummary?> SummaryAsync(Guid actor,CancellationToken ct)
    {
        if(!await IsAdmin(actor,ct))return null;
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        var today=DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(),Zone).DateTime);var start=today.AddDays(-6);
        var visitCounts=await db.Visits.AsNoTracking().Where(v=>v.VisitedOn>=start&&v.VisitedOn<=today).GroupBy(v=>v.VisitedOn)
            .Select(g=>new{Date=g.Key,Count=g.Count()}).ToDictionaryAsync(x=>x.Date,x=>x.Count,ct);
        var bookingCounts=await db.Bookings.AsNoTracking().Where(b=>b.Date>=start&&b.Date<=today).GroupBy(b=>b.Date)
            .Select(g=>new{Date=g.Key,Count=g.Count()}).ToDictionaryAsync(x=>x.Date,x=>x.Count,ct);
        var series=Enumerable.Range(0,7).Select(i=>{var date=start.AddDays(i);return new AdminSeriesDay(Iso(date),visitCounts.GetValueOrDefault(date),bookingCounts.GetValueOrDefault(date));}).ToList();
        var statuses=await db.Bookings.AsNoTracking().GroupBy(b=>b.Status).OrderBy(g=>g.Key).Select(g=>new AdminCount(g.Key,g.Count())).ToListAsync(ct);
        var cities=await db.Businesses.AsNoTracking().GroupBy(b=>b.City).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key)
            .Select(g=>new AdminCount(g.Key==""?"نامشخص":g.Key,g.Count())).ToListAsync(ct);
        var recent=await BookingRows(0,8,ct);
        var result=new AdminSummary(await db.AccountRoles.CountAsync(r=>r.Role=="customer",ct),await db.Businesses.CountAsync(ct),
            await db.Visits.CountAsync(ct),await db.Bookings.CountAsync(ct),series,statuses,cities,recent);
        await tx.CommitAsync(ct);return result;
    }

    private async Task<List<AdminReportRow>> BookingRows(int skip,int take,CancellationToken ct)
    {
        var rows=await (from q in db.Bookings.AsNoTracking()
            join s in db.BusinessServices.AsNoTracking() on q.BusinessServiceId equals s.Id
            join b in db.Businesses.AsNoTracking() on q.BusinessId equals b.Id
            orderby q.CreatedUtc descending,q.Id
            select new{q.Id,Name=s.Name,Detail=b.Name,q.Status,q.Date}).Skip(skip).Take(take).ToListAsync(ct);
        return rows.Select(r=>new AdminReportRow(r.Id,r.Name,r.Detail,r.Status,Iso(r.Date))).ToList();
    }

    public async Task<List<AdminReportRow>?> RowsAsync(Guid actor,string kind,int skip,int take,CancellationToken ct)
    {
        if(!await IsAdmin(actor,ct))return null;
        switch(kind)
        {
            case "users":
                var users=await db.Accounts.AsNoTracking().Where(a=>db.AccountRoles.Any(r=>r.AccountId==a.Id&&r.Role=="customer"))
                    .OrderByDescending(a=>a.CreatedUtc).ThenBy(a=>a.Id).Skip(skip).Take(take)
                    .Select(a=>new{a.Id,a.DisplayName,Hint=a.Mobile.Substring(9),a.CreatedUtc}).ToListAsync(ct);
                return users.Select(a=>new AdminReportRow(a.Id,a.DisplayName,"••••"+a.Hint,"customer",Iso(a.CreatedUtc))).ToList();
            case "businesses":
                var businesses=await db.Businesses.AsNoTracking().OrderByDescending(b=>b.CreatedUtc).ThenBy(b=>b.Id).Skip(skip).Take(take)
                    .Select(b=>new{b.Id,b.Name,b.City,b.CategoryId,b.CreatedUtc}).ToListAsync(ct);
                return businesses.Select(b=>new AdminReportRow(b.Id,b.Name,b.City,b.CategoryId==null?"incomplete":"registered",Iso(b.CreatedUtc))).ToList();
            case "services":
                var services=await (from s in db.BusinessServices.AsNoTracking()
                    join b in db.Businesses.AsNoTracking() on s.BusinessId equals b.Id
                    orderby s.Name,s.Id select new{s.Id,s.Name,Business=b.Name,s.IntervalDays,s.RecurrenceUnit,s.IsActive}).Skip(skip).Take(take).ToListAsync(ct);
                return services.Select(s=>new AdminReportRow(s.Id,s.Name,s.Business,s.IntervalDays.ToString(CultureInfo.InvariantCulture),"",s.RecurrenceUnit)).ToList();
            case "visits":
                var visits=await (from v in db.Visits.AsNoTracking()
                    join b in db.Businesses.AsNoTracking() on v.BusinessId equals b.Id
                    orderby v.VisitedOn descending,v.Id select new{v.Id,v.ServiceName,Business=b.Name,v.VisitedOn}).Skip(skip).Take(take).ToListAsync(ct);
                return visits.Select(v=>new AdminReportRow(v.Id,v.ServiceName,v.Business,"registered",Iso(v.VisitedOn))).ToList();
            case "bookings":return await BookingRows(skip,take,ct);
            case "notifications":
                var notifications=await (from n in db.Notifications.AsNoTracking()
                    join b in db.Businesses.AsNoTracking() on n.BusinessId equals (Guid?)b.Id into businessesForNotice
                    from b in businessesForNotice.DefaultIfEmpty()
                    orderby n.CreatedUtc descending,n.Id select new{n.Id,n.Kind,Business=b==null?"":b.Name,n.ReadUtc,n.CreatedUtc}).Skip(skip).Take(take).ToListAsync(ct);
                return notifications.Select(n=>new AdminReportRow(n.Id,n.Kind,n.Business,n.ReadUtc==null?"unread":"read",Iso(n.CreatedUtc))).ToList();
            default:return null;
        }
    }
}
