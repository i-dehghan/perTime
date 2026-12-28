using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

internal static class WorkspaceAppointmentReminders
{
    internal static Task<int> Initialize(WorkspaceDb db)=>db.Database.ExecuteSqlRawAsync("""
      CREATE TABLE IF NOT EXISTS LocalAppointmentReminders (
        BookingId INTEGER PRIMARY KEY REFERENCES DemoBookings(Id), Enabled INTEGER NOT NULL CHECK(Enabled IN (0,1)),
        Amount INTEGER NOT NULL, Unit TEXT NOT NULL, SmsEnabled INTEGER NOT NULL CHECK(SmsEnabled IN (0,1)),
        PushEnabled INTEGER NOT NULL CHECK(PushEnabled IN (0,1)),
        CHECK((Unit='days' AND Amount BETWEEN 1 AND 30) OR (Unit='hours' AND Amount BETWEEN 1 AND 720)),
        CHECK(Enabled=1 OR (SmsEnabled=0 AND PushEnabled=0))
      )
      """);

    private sealed record BookingReminderRow(int BookingId,string CustomerId,string BusinessName,string Service,string Date,string Start,string Status,bool Enabled,int Amount,string Unit,bool SmsEnabled,bool PushEnabled)
    {
        public AppointmentReminderPreference Preference()=>new(Enabled,Amount,Unit,SmsEnabled,PushEnabled);
    }
    internal static void Map(RouteGroupBuilder api)
    {
        var group=api.MapGroup("/customer/bookings/{id:int}/reminder").RequireAuthorization(p=>p.RequireRole("customer"));
        group.MapGet("",async Task<IResult> (int id,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            var row=await Read(db,id,user,ct);return row is null?Results.NotFound():Results.Ok(row.Preference());
        });
        group.MapPost("",async Task<IResult> (int id,AppointmentReminderPreference input,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(input is null||!input.IsValid)return Results.BadRequest();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            var row=await Read(db,id,user,ct);
            if(row is null)return Results.NotFound();
            var date=DateOnly.ParseExact(row.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture);
            var time=TimeOnly.ParseExact(row.Start,"HH:mm",CultureInfo.InvariantCulture);
            if(row.Status is not ("pending" or "accepted")||AppointmentReminderPolicy.AppointmentUtc(date,time) is not {} at||at<=DateTimeOffset.UtcNow)return Results.Conflict();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO LocalAppointmentReminders(BookingId,Enabled,Amount,Unit,SmsEnabled,PushEnabled)
                VALUES ({id},{input.Enabled},{input.Amount},{input.Unit},{input.SmsEnabled},{input.PushEnabled})
                ON CONFLICT(BookingId) DO UPDATE SET Enabled=excluded.Enabled,Amount=excluded.Amount,Unit=excluded.Unit,SmsEnabled=excluded.SmsEnabled,PushEnabled=excluded.PushEnabled
                """,ct);
            await tx.CommitAsync(ct);return Results.NoContent();
        });
    }
    private static Task<BookingReminderRow?> Read(WorkspaceDb db,int id,ClaimsPrincipal user,CancellationToken ct)=>
        db.Database.SqlQuery<BookingReminderRow>($"""
          SELECT q.Id AS BookingId,q.CustomerId,b.Name AS BusinessName,s.Name AS Service,q.Date,q.Start,q.Status,
                 COALESCE(p.Enabled,0) AS Enabled,COALESCE(p.Amount,3) AS Amount,COALESCE(p.Unit,'days') AS Unit,
                 COALESCE(p.SmsEnabled,0) AS SmsEnabled,COALESCE(p.PushEnabled,0) AS PushEnabled
            FROM DemoBookings q JOIN DemoBusinesses b ON b.Id=q.BusinessId
            JOIN DemoServices s ON s.Id=q.ServiceId AND s.BusinessId=q.BusinessId
            JOIN DemoClientMobiles m ON m.ClientId=q.ClientId AND m.BusinessId=q.BusinessId
            LEFT JOIN LocalAppointmentReminders p ON p.BookingId=q.Id
           WHERE q.Id={id} AND q.CustomerId={user.FindFirstValue(ClaimTypes.NameIdentifier)}
             AND m.Mobile={WorkspaceIdentity.Mobile(user)} AND ({WorkspaceIdentity.IsLegacy(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=q.ClientId))
          """).SingleOrDefaultAsync(ct);

    internal static async Task<int> GenerateAsync(WorkspaceDb db,DateTimeOffset now,CancellationToken ct,string? account=null)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var today=DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now,TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran")).DateTime);
        var from=today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        var until=today.AddDays(31).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        var candidates=await db.Database.SqlQuery<BookingReminderRow>($"""
           SELECT q.Id AS BookingId,q.CustomerId,b.Name AS BusinessName,s.Name AS Service,q.Date,q.Start,q.Status,
                  p.Enabled,p.Amount,p.Unit,p.SmsEnabled,p.PushEnabled
             FROM LocalAppointmentReminders p JOIN DemoBookings q ON q.Id=p.BookingId
             JOIN DemoBusinesses b ON b.Id=q.BusinessId JOIN DemoServices s ON s.Id=q.ServiceId AND s.BusinessId=q.BusinessId
             LEFT JOIN DemoCustomerBusinessSettings setting ON setting.BusinessId=q.BusinessId AND setting.CustomerId=q.CustomerId
            WHERE ({account} IS NULL OR q.CustomerId={account}) AND p.Enabled=1 AND q.Status='accepted' AND q.Date>={from} AND q.Date<={until}
              AND (q.CustomerId='customer-demo' OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=q.ClientId))
              AND COALESCE(setting.Enabled,1)=1
           """).ToListAsync(ct);
        var count=0;
        foreach(var row in candidates)
        {
            var date=DateOnly.ParseExact(row.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture);var start=TimeOnly.ParseExact(row.Start,"HH:mm",CultureInfo.InvariantCulture);
            if(!AppointmentReminderPolicy.IsDue(date,start,row.Preference(),now))continue;
            var key=$"appointment:{row.BookingId}:{row.Date}:{row.Start}";
            // Only in-app delivery in isolated SQLite; never contact an external service.
            count+=await db.Database.ExecuteSqlInterpolatedAsync($"""
               INSERT INTO DemoNotifications(Recipient,SourceKey,Kind,Action,BusinessName,Service,Date,CreatedUtc)
               VALUES ({row.CustomerId},{key},'appointment_reminder','appointment_due',{row.BusinessName},{row.Service},{row.Date},{now.ToString("O",CultureInfo.InvariantCulture)})
               ON CONFLICT(Recipient,SourceKey) DO NOTHING
               """,ct);
        }
        await tx.CommitAsync(ct);return count;
    }
}

internal sealed class WorkspaceAppointmentReminderWorker(IServiceScopeFactory scopes,ILogger<WorkspaceAppointmentReminderWorker> logger):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(30));
        do
        {
            try
            {
                await using var scope=scopes.CreateAsyncScope();
                await WorkspaceAppointmentReminders.GenerateAsync(scope.ServiceProvider.GetRequiredService<WorkspaceDb>(),DateTimeOffset.UtcNow,stoppingToken);
            }
            catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){break;}
            catch(Exception e){logger.LogWarning("Local appointment reminder pass failed ({ErrorType}).",e.GetType().Name);}
        }while(await timer.WaitForNextTickAsync(stoppingToken));
    }
}
