using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

internal static class WorkspaceNotifications
{
    private sealed record Preference(bool Enabled,int Days);
    private sealed record Notice(int Id,string Kind,string Action,string BusinessName,string Service,string Date,string CreatedUtc,bool IsRead);
    private sealed record Reminder(int VisitId,string BusinessName,string Service,string VisitDate,string NextDate,int Weekdays,string? OverrideDate,DateTimeOffset? ProviderDueAtUtc);
    public static async Task Initialize(WorkspaceDb db)
    {
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoNotificationPreferences (CustomerId TEXT PRIMARY KEY, Enabled INTEGER NOT NULL CHECK(Enabled IN (0,1)), Days INTEGER NOT NULL CHECK(Days BETWEEN 1 AND 30))");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoNotifications (Id INTEGER PRIMARY KEY AUTOINCREMENT, Recipient TEXT NOT NULL, SourceKey TEXT NOT NULL, Kind TEXT NOT NULL, Action TEXT NOT NULL, BusinessName TEXT NOT NULL, Service TEXT NOT NULL, Date TEXT NOT NULL, CreatedUtc TEXT NOT NULL, IsRead INTEGER NOT NULL DEFAULT 0 CHECK(IsRead IN (0,1)), UNIQUE(Recipient,SourceKey))");
        // Existing notices used a bare account recipient. The event identifies the
        // actual side; role-prefix it in place (IDs/read flags and data retained).
        await db.Database.ExecuteSqlRawAsync("""
            UPDATE OR IGNORE DemoNotifications SET Recipient='booking:customer:'||Recipient
             WHERE Kind='booking' AND Recipient NOT LIKE 'booking:%' AND EXISTS(
                 SELECT 1 FROM DemoBookingEvents e JOIN DemoBookings q ON q.Id=e.BookingId
                  WHERE DemoNotifications.SourceKey='booking:'||e.Id AND q.CustomerId=DemoNotifications.Recipient)
            """);
        await db.Database.ExecuteSqlRawAsync("""
            UPDATE OR IGNORE DemoNotifications SET Recipient='booking:provider:'||Recipient
             WHERE Kind='booking' AND Recipient NOT LIKE 'booking:%' AND EXISTS(
                 SELECT 1 FROM DemoBookingEvents e JOIN DemoBookings q ON q.Id=e.BookingId
                 JOIN DemoBusinesses b ON b.Id=q.BusinessId WHERE DemoNotifications.SourceKey='booking:'||e.Id AND b.Owner=DemoNotifications.Recipient)
            """);
    }
    private static string Owner(ClaimsPrincipal user)=>user.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private static string MembershipRecipient(string role,string owner)=>"membership:"+role+":"+owner;
    private static string MembershipRecipient(ClaimsPrincipal user)=>MembershipRecipient(user.IsInRole("customer")?"customer":"provider",Owner(user));
    private static string BookingRecipient(ClaimsPrincipal user)=>"booking:"+(user.IsInRole("customer")?"customer":"provider")+":"+Owner(user);
    // Materialize the exact new audit event in both role inboxes, in the mutation
    // transaction. Older rows are migrated below without changing their read state.
    internal static async Task<string?> RecordBooking(WorkspaceDb db,int bookingId,int eventId,CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO DemoNotifications(Recipient,SourceKey,Kind,Action,BusinessName,Service,Date,CreatedUtc)
            SELECT 'booking:customer:'||q.CustomerId,'booking:'||e.Id,'booking',e.Action,b.Name,s.Name,e.Date,e.CreatedUtc
              FROM DemoBookingEvents e JOIN DemoBookings q ON q.Id=e.BookingId
              JOIN DemoBusinesses b ON b.Id=q.BusinessId JOIN DemoServices s ON s.Id=q.ServiceId AND s.BusinessId=q.BusinessId
             WHERE e.Id={eventId} AND q.Id={bookingId} AND e.Action<>'created'
            ON CONFLICT(Recipient,SourceKey) DO NOTHING
            """,ct);
        // If a customer cancels after consent was revoked, retain their own notice,
        // but do not disclose the former customer's action to a revoked provider.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO DemoNotifications(Recipient,SourceKey,Kind,Action,BusinessName,Service,Date,CreatedUtc)
            SELECT 'booking:provider:'||b.Owner,'booking:'||e.Id,'booking',e.Action,b.Name,'',e.Date,e.CreatedUtc
              FROM DemoBookingEvents e JOIN DemoBookings q ON q.Id=e.BookingId
              JOIN DemoBusinesses b ON b.Id=q.BusinessId
             WHERE e.Id={eventId} AND q.Id={bookingId} AND (b.Owner='provider-demo' OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=q.ClientId))
            ON CONFLICT(Recipient,SourceKey) DO NOTHING
            """,ct);
        return await db.Database.SqlQuery<string>($"""
            SELECT b.Owner AS Value FROM DemoBookings q JOIN DemoBusinesses b ON b.Id=q.BusinessId
             WHERE q.Id={bookingId} AND (b.Owner='provider-demo' OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=q.ClientId))
            """).SingleOrDefaultAsync(ct);
    }

    // Keep membership alerts scoped to the role, even for an account which owns a business
    // and is also a customer. The source keys make retries and recovery idempotent.
    internal static async Task RecordMembershipDecision(WorkspaceDb db,int id,string customer,string state,string decidedUtc,CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO DemoNotifications(Recipient,SourceKey,Kind,Action,BusinessName,Service,Date,CreatedUtc)
            SELECT 'membership:provider:'||b.Owner,'relationship:'||r.Id||':'||{state},'relationship','relationship_'||{state},
                   b.Name,'••••'||substr(r.Mobile,-4),substr({decidedUtc},1,10),{decidedUtc}
              FROM LocalBusinessRelationships r JOIN DemoBusinesses b ON b.Id=r.BusinessId WHERE r.Id={id} AND (r.Direction='provider' OR {state}='revoked')
            ON CONFLICT(Recipient,SourceKey) DO NOTHING
            """,ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO DemoNotifications(Recipient,SourceKey,Kind,Action,BusinessName,Service,Date,CreatedUtc)
            SELECT {MembershipRecipient("customer",customer)},'relationship:'||r.Id||':'||{state},'relationship','relationship_customer_'||{state},
                   b.Name,'',substr({decidedUtc},1,10),{decidedUtc}
              FROM LocalBusinessRelationships r JOIN DemoBusinesses b ON b.Id=r.BusinessId WHERE r.Id={id}
            ON CONFLICT(Recipient,SourceKey) DO NOTHING
            """,ct);
    }
    internal static Task RecordCustomerMembershipRequest(WorkspaceDb db,int id,CancellationToken ct)=>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO DemoNotifications(Recipient,SourceKey,Kind,Action,BusinessName,Service,Date,CreatedUtc)
            SELECT 'membership:provider:'||b.Owner,'relationship:'||r.Id||':request','relationship','relationship_request',
                   b.Name,'••••'||substr(r.Mobile,-4),substr(r.RequestedUtc,1,10),r.RequestedUtc
              FROM LocalBusinessRelationships r JOIN DemoBusinesses b ON b.Id=r.BusinessId WHERE r.Id={id} AND r.Direction='customer'
            ON CONFLICT(Recipient,SourceKey) DO NOTHING
            """,ct);
    internal static Task RecordMembershipInvite(WorkspaceDb db,int businessId,string nationalMobile,CancellationToken ct)=>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO DemoNotifications(Recipient,SourceKey,Kind,Action,BusinessName,Service,Date,CreatedUtc)
            SELECT 'membership:customer:'||a.Id,'relationship:'||r.Id||':invite','relationship','relationship_invite',
                   b.Name,'',substr(r.RequestedUtc,1,10),r.RequestedUtc
              FROM LocalBusinessRelationships r JOIN DemoBusinesses b ON b.Id=r.BusinessId
              JOIN LocalAcceptanceAccounts a ON a.Mobile='+98'||substr(r.Mobile,2)
             WHERE r.BusinessId={businessId} AND r.Mobile={nationalMobile} AND r.State='pending' AND r.Direction='provider'
            ON CONFLICT(Recipient,SourceKey) DO NOTHING
            """,ct);
    private static async Task RecoverMembership(WorkspaceDb db,ClaimsPrincipal user,CancellationToken ct)
    {
        // Old engineering workspace has no consent table. Existing synthetic seed grants
        // were created with identical request/decision timestamps and must not spam users.
        if(WorkspaceIdentity.IsLegacy(user)||WorkspaceConsent.IsLegacyProvider(user))return;
        if(!await db.Database.SqlQueryRaw<int>("SELECT 1 AS Value FROM sqlite_master WHERE type='table' AND name='LocalBusinessRelationships'").AnyAsync(ct))return;
        var recipient=MembershipRecipient(user);
        if(user.IsInRole("customer"))
        {
            var mobile=WorkspaceIdentity.Mobile(user);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO DemoNotifications(Recipient,SourceKey,Kind,Action,BusinessName,Service,Date,CreatedUtc)
                SELECT {recipient},'relationship:'||r.Id||':invite','relationship','relationship_invite',
                       b.Name,'',substr(r.RequestedUtc,1,10),r.RequestedUtc
                  FROM LocalBusinessRelationships r JOIN DemoBusinesses b ON b.Id=r.BusinessId
                 WHERE r.Mobile={mobile} AND r.State='pending' AND r.Direction='provider'
                ON CONFLICT(Recipient,SourceKey) DO NOTHING
                """,ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO DemoNotifications(Recipient,SourceKey,Kind,Action,BusinessName,Service,Date,CreatedUtc)
                SELECT {recipient},'relationship:'||r.Id||':'||r.State,'relationship','relationship_customer_'||r.State,
                       b.Name,'',substr(r.DecidedUtc,1,10),r.DecidedUtc
                  FROM LocalBusinessRelationships r JOIN DemoBusinesses b ON b.Id=r.BusinessId
                 WHERE r.Mobile={mobile} AND r.State<>'pending' AND r.DecidedUtc<>r.RequestedUtc
                ON CONFLICT(Recipient,SourceKey) DO NOTHING
                """,ct);
        }
        else
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO DemoNotifications(Recipient,SourceKey,Kind,Action,BusinessName,Service,Date,CreatedUtc)
                SELECT {recipient},'relationship:'||r.Id||':'||r.State,'relationship','relationship_'||r.State,
                       b.Name,'••••'||substr(r.Mobile,-4),substr(r.DecidedUtc,1,10),r.DecidedUtc
                  FROM LocalBusinessRelationships r JOIN DemoBusinesses b ON b.Id=r.BusinessId
                 WHERE b.Owner={Owner(user)} AND r.State<>'pending' AND r.DecidedUtc<>r.RequestedUtc AND (r.Direction='provider' OR r.State='revoked')
                ON CONFLICT(Recipient,SourceKey) DO NOTHING
                """,ct);
        }
    }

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
            SELECT {BookingRecipient(user)},'booking:'||e.Id,'booking',e.Action,b.Name,CASE WHEN {isCustomer}=1 THEN s.Name ELSE '' END,e.Date,e.CreatedUtc
              FROM DemoBookingEvents e JOIN DemoBookings q ON q.Id=e.BookingId
              JOIN DemoBusinesses b ON b.Id=q.BusinessId JOIN DemoServices s ON s.Id=q.ServiceId AND s.BusinessId=q.BusinessId
             WHERE (({isCustomer}=1 AND q.CustomerId={owner} AND e.Action<>'created') OR ({isCustomer}=0 AND b.Owner={owner} AND ({WorkspaceConsent.IsLegacyProvider(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=q.ClientId))))
            ON CONFLICT(Recipient,SourceKey) DO NOTHING
            """,ct);
        if(isCustomer)
        {
            var prefs=await Preferences(db,user,ct);
            if(prefs.Enabled)
            {
                var now=DateTimeOffset.UtcNow;var today=ServiceRecurrence.Today(now);
                var rows=await db.Database.SqlQuery<Reminder>($"""
                  SELECT v.Id AS VisitId,b.Name AS BusinessName,v.Service,v.Date AS VisitDate,v.NextDate,COALESCE(w.Weekdays,0) AS Weekdays,o.OverrideDate,rr.ProviderDueAtUtc
                    FROM DemoClientVisits v JOIN DemoClientMobiles m ON m.ClientId=v.ClientId AND m.BusinessId=v.BusinessId
                    JOIN DemoBusinesses b ON b.Id=v.BusinessId
                    LEFT JOIN DemoCustomerBusinessSettings setting ON setting.BusinessId=b.Id AND setting.CustomerId={Owner(user)}
                    LEFT JOIN DemoCustomerWeekdays w ON w.BusinessId=b.Id AND w.CustomerId={Owner(user)}
                    LEFT JOIN DemoCustomerDueOverrides o ON o.VisitId=v.Id AND o.CustomerId={Owner(user)}
                    LEFT JOIN LocalVisitRecurrences rr ON rr.VisitId=v.Id
                   WHERE m.Mobile={WorkspaceIdentity.Mobile(user)} AND ({WorkspaceIdentity.IsLegacy(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=m.ClientId)) AND COALESCE(setting.Enabled,1)=1
                     AND NOT EXISTS(SELECT 1 FROM LocalInactiveServices i WHERE i.ServiceId=v.ServiceId)
                  """).ToListAsync(ct);
                foreach(var row in rows)
                {
                    var due=WorkspaceSchedule.Suggest(DateOnly.ParseExact(row.NextDate,"yyyy-MM-dd",CultureInfo.InvariantCulture),row.Weekdays);
                    if(row.OverrideDate is not null&&string.CompareOrdinal(row.OverrideDate,row.VisitDate)>0)due=DateOnly.ParseExact(row.OverrideDate,"yyyy-MM-dd",CultureInfo.InvariantCulture);
                    string key;
                    if(row.ProviderDueAtUtc is { } providerAt)
                    {
                        var dueAt=ServiceRecurrence.MoveToDate(providerAt,due)??providerAt;
                        var start=ServiceRecurrence.MoveToDate(dueAt,ServiceRecurrence.Today(dueAt).AddDays(-prefs.Days))??dueAt.AddDays(-prefs.Days);
                        if(now<start||now>dueAt)continue;
                        due=ServiceRecurrence.Today(dueAt);
                        key=$"reminder:{row.VisitId}:{dueAt.UtcDateTime.ToString("yyyyMMddHHmm",CultureInfo.InvariantCulture)}";
                    }
                    else
                    {
                        if(due<today||due>today.AddDays(prefs.Days))continue;
                        key=$"reminder:{row.VisitId}:{Iso(due)}";
                    }
                    var date=Iso(due);
                    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoNotifications(Recipient,SourceKey,Kind,Action,BusinessName,Service,Date,CreatedUtc) VALUES ({owner},{key},'reminder','due',{row.BusinessName},{row.Service},{date},{DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture)}) ON CONFLICT(Recipient,SourceKey) DO NOTHING",ct);
                }
            }
        }
        await tx.CommitAsync(ct);
    }
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/notifications",async (ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            await RecoverMembership(db,user,ct);
            if(user.IsInRole("customer"))await WorkspaceAppointmentReminders.GenerateAsync(db,DateTimeOffset.UtcNow,ct,Owner(user));
            return await db.Database.SqlQuery<Notice>($"SELECT Id,Kind,Action,BusinessName,Service,Date,CreatedUtc,IsRead FROM DemoNotifications WHERE (Recipient={Owner(user)} AND Kind<>'booking' AND (Kind NOT IN ('reminder','appointment_reminder') OR {user.IsInRole("customer")}=1)) OR Recipient={MembershipRecipient(user)} OR Recipient={BookingRecipient(user)} ORDER BY CreatedUtc DESC,Id DESC").ToListAsync(ct);
        }).RequireAuthorization(p=>p.RequireRole("customer","provider"));
        api.MapPost("/notifications/simulate",async (ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{await Sync(db,user,ct);return Results.NoContent();}).RequireAuthorization(p=>p.RequireRole("customer","provider"));
        api.MapPost("/notifications/{id:int}/read",async Task<IResult> (int id,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            var changed=await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoNotifications SET IsRead=1 WHERE Id={id} AND ((Recipient={Owner(user)} AND Kind<>'booking' AND (Kind NOT IN ('reminder','appointment_reminder') OR {user.IsInRole("customer")}=1)) OR Recipient={MembershipRecipient(user)} OR Recipient={BookingRecipient(user)})",ct);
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
