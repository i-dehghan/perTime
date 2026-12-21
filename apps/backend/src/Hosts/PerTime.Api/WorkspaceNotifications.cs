using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

internal static class WorkspaceNotifications
{
    private sealed record Preference(bool Enabled,int Days);
    private sealed record Notice(int Id,string Kind,string Action,string BusinessName,string Service,string Date,string CreatedUtc,bool IsRead);
    private sealed record Reminder(int VisitId,string BusinessName,string Service,string VisitDate,string NextDate,int Weekdays,string? OverrideDate);
    public static async Task Initialize(WorkspaceDb db)
    {
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoNotificationPreferences (CustomerId TEXT PRIMARY KEY, Enabled INTEGER NOT NULL CHECK(Enabled IN (0,1)), Days INTEGER NOT NULL CHECK(Days BETWEEN 1 AND 30))");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoNotifications (Id INTEGER PRIMARY KEY AUTOINCREMENT, Recipient TEXT NOT NULL, SourceKey TEXT NOT NULL, Kind TEXT NOT NULL, Action TEXT NOT NULL, BusinessName TEXT NOT NULL, Service TEXT NOT NULL, Date TEXT NOT NULL, CreatedUtc TEXT NOT NULL, IsRead INTEGER NOT NULL DEFAULT 0 CHECK(IsRead IN (0,1)), UNIQUE(Recipient,SourceKey))");
    }
    private static string Owner(ClaimsPrincipal user)=>user.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private static async Task<Preference> Preferences(WorkspaceDb db,ClaimsPrincipal user,CancellationToken ct)=>await db.Database.SqlQuery<Preference>($"SELECT Enabled,Days FROM DemoNotificationPreferences WHERE CustomerId={Owner(user)}").SingleOrDefaultAsync(ct)??new(true,await WorkspaceAdministration.ReminderDays(db,ct));
    private static string Iso(DateOnly d)=>d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    private static async Task Sync(WorkspaceDb db,ClaimsPrincipal user,CancellationToken ct)
    {
        var owner=Owner(user);
        var isCustomer=user.IsInRole("customer");
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        // Durable event IDs make regeneration safe. Read and state are never overwritten.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO DemoNotifications(Recipient,SourceKey,Kind,Action,BusinessName,Service,Date,CreatedUtc)
            SELECT {owner},'booking:'||e.Id,'booking',e.Action,b.Name,s.Name,e.Date,e.CreatedUtc
              FROM DemoBookingEvents e JOIN DemoBookings q ON q.Id=e.BookingId
              JOIN DemoBusinesses b ON b.Id=q.BusinessId JOIN DemoServices s ON s.Id=q.ServiceId AND s.BusinessId=q.BusinessId
             WHERE e.Actor<>{owner} AND (({isCustomer}=1 AND q.CustomerId={owner}) OR ({isCustomer}=0 AND b.Owner={owner} AND ({WorkspaceConsent.IsLegacyProvider(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=q.ClientId))))
            ON CONFLICT(Recipient,SourceKey) DO NOTHING
            """,ct);
        if(isCustomer)
        {
            var prefs=await Preferences(db,user,ct);
            if(prefs.Enabled)
            {
                var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3.5));
                var rows=await db.Database.SqlQuery<Reminder>($"""
                  SELECT v.Id AS VisitId,b.Name AS BusinessName,v.Service,v.Date AS VisitDate,v.NextDate,COALESCE(w.Weekdays,0) AS Weekdays,o.OverrideDate
                    FROM DemoClientVisits v JOIN DemoClientMobiles m ON m.ClientId=v.ClientId AND m.BusinessId=v.BusinessId
                    JOIN DemoBusinesses b ON b.Id=v.BusinessId
                    LEFT JOIN DemoCustomerBusinessSettings setting ON setting.BusinessId=b.Id AND setting.CustomerId={Owner(user)}
                    LEFT JOIN DemoCustomerWeekdays w ON w.BusinessId=b.Id AND w.CustomerId={Owner(user)}
                    LEFT JOIN DemoCustomerDueOverrides o ON o.VisitId=v.Id AND o.CustomerId={Owner(user)}
                   WHERE m.Mobile={WorkspaceIdentity.Mobile(user)} AND ({WorkspaceIdentity.IsLegacy(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=m.ClientId)) AND COALESCE(setting.Enabled,1)=1
                  """).ToListAsync(ct);
                foreach(var row in rows)
                {
                    var due=WorkspaceSchedule.Suggest(DateOnly.ParseExact(row.NextDate,"yyyy-MM-dd",CultureInfo.InvariantCulture),row.Weekdays);
                    if(row.OverrideDate is not null&&string.CompareOrdinal(row.OverrideDate,row.VisitDate)>0)due=DateOnly.ParseExact(row.OverrideDate,"yyyy-MM-dd",CultureInfo.InvariantCulture);
                    if(due<today||due>today.AddDays(prefs.Days))continue;
                    var date=Iso(due);var key=$"reminder:{row.VisitId}:{date}";
                    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoNotifications(Recipient,SourceKey,Kind,Action,BusinessName,Service,Date,CreatedUtc) VALUES ({owner},{key},'reminder','due',{row.BusinessName},{row.Service},{date},{DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture)}) ON CONFLICT(Recipient,SourceKey) DO NOTHING",ct);
                }
            }
        }
        await tx.CommitAsync(ct);
    }
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/notifications",async (ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>await db.Database.SqlQuery<Notice>($"SELECT Id,Kind,Action,BusinessName,Service,Date,CreatedUtc,IsRead FROM DemoNotifications WHERE Recipient={Owner(user)} ORDER BY CreatedUtc DESC,Id DESC").ToListAsync(ct)).RequireAuthorization(p=>p.RequireRole("customer","provider"));
        api.MapPost("/notifications/simulate",async (ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{await Sync(db,user,ct);return Results.NoContent();}).RequireAuthorization(p=>p.RequireRole("customer","provider"));
        api.MapPost("/notifications/{id:int}/read",async Task<IResult> (int id,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            var changed=await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoNotifications SET IsRead=1 WHERE Id={id} AND Recipient={Owner(user)}",ct);
            return changed==0?Results.NotFound():Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("customer","provider"));
        api.MapGet("/customer/reminder-preferences",async (ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>await Preferences(db,user,ct)).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapPost("/customer/reminder-preferences",async Task<IResult> (Preference input,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(input.Days is <1 or >30)return Results.BadRequest();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoNotificationPreferences(CustomerId,Enabled,Days) VALUES ({Owner(user)},{input.Enabled},{input.Days}) ON CONFLICT(CustomerId) DO UPDATE SET Enabled=excluded.Enabled,Days=excluded.Days",ct);
            return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("customer"));
    }
}
