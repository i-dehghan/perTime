using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

internal static class WorkspaceBookings
{
    internal sealed record BookingRow(int Id,int BusinessId,string BusinessName,int ServiceId,string Service,string Date,string Start,string End,string Status,string CustomerName);
    private sealed record OccupiedInterval(string Start,string End);
    private sealed record BookingServiceOption(int Id,string Name,int CategoryId,int IntervalDays,int? DurationMinutes);
    private sealed record BookingInput(int BusinessId,int ServiceId,DateOnly Date,string Start,string End);
    private sealed record RescheduleInput(DateOnly Date,string Start,string End);
    private sealed record StatusInput(string? Status);
    private sealed record BookingIdentity(int Id,int BusinessId,int ServiceId,string CustomerId,string Date,string Start,string End,string Status);
    public static async Task Initialize(WorkspaceDb db)
    {
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoBookings (Id INTEGER PRIMARY KEY AUTOINCREMENT, BusinessId INTEGER NOT NULL REFERENCES DemoBusinesses(Id), ServiceId INTEGER NOT NULL REFERENCES DemoServices(Id), ClientId INTEGER NOT NULL REFERENCES DemoClients(Id), CustomerId TEXT NOT NULL, Date TEXT NOT NULL, Start TEXT NOT NULL, End TEXT NOT NULL, Status TEXT NOT NULL CHECK(Status IN ('pending','accepted','rejected','cancelled')))");
        await db.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_DemoBookings_BusinessDate ON DemoBookings(BusinessId,Date,Status)");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoBookingEvents (Id INTEGER PRIMARY KEY AUTOINCREMENT, BookingId INTEGER NOT NULL REFERENCES DemoBookings(Id), Actor TEXT NOT NULL, Action TEXT NOT NULL, Date TEXT NOT NULL, Start TEXT NOT NULL, End TEXT NOT NULL, CreatedUtc TEXT NOT NULL)");
    }
    private static string Owner(ClaimsPrincipal user)=>user.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private static string Iso(DateOnly d)=>d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    private static Task<bool> Owns(WorkspaceDb db,int id,ClaimsPrincipal user,CancellationToken ct)=>db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoBusinesses WHERE Id={id} AND Owner={Owner(user)}").AnyAsync(ct);
    private static Task<int> Client(WorkspaceDb db,int id,ClaimsPrincipal user,CancellationToken ct)=>db.Database.SqlQuery<int>($"SELECT m.ClientId AS Value FROM DemoClientMobiles m JOIN DemoClients c ON c.Id=m.ClientId AND c.BusinessId=m.BusinessId WHERE m.BusinessId={id} AND m.Mobile={WorkspaceIdentity.Mobile(user)} AND ({WorkspaceIdentity.IsLegacy(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=m.ClientId))").SingleOrDefaultAsync(ct);
    private static Task<BookingIdentity?> Find(WorkspaceDb db,int id,CancellationToken ct)=>db.Database.SqlQuery<BookingIdentity>($"SELECT Id,BusinessId,ServiceId,CustomerId,Date,Start,End,Status FROM DemoBookings WHERE Id={id}").SingleOrDefaultAsync(ct);
    private static bool Active(BookingIdentity row)=>row.Status is "pending" or "accepted";
    private static async Task<bool> Available(WorkspaceDb db,int businessId,DateOnly date,string start,string end,int exclude,string customerId,CancellationToken ct,bool enforceSlot=false,int? durationMinutes=null)
    {
        var now=DateTime.UtcNow.AddHours(3.5);
        var nowDate=DateOnly.FromDateTime(now);
        if(date<nowDate||date.Year>2100||string.IsNullOrEmpty(start)||string.IsNullOrEmpty(end)||(date==nowDate&&string.CompareOrdinal(start,now.ToString("HH:mm",CultureInfo.InvariantCulture))<=0))return false;
        var schedule=await WorkspaceSchedules.Read(db,businessId,ct);
        if(!WorkspaceSchedules.Available(schedule,date,start,end))return false;
        if(enforceSlot)
        {
            var work=schedule.Days[((int)date.DayOfWeek+1)%7];
            var from=TimeOnly.ParseExact(start,"HH:mm",CultureInfo.InvariantCulture);
            var until=TimeOnly.ParseExact(end,"HH:mm",CultureInfo.InvariantCulture);
            bool Fits(string x,string y)=>BookingAvailability.IsSlot(TimeOnly.ParseExact(x,"HH:mm",CultureInfo.InvariantCulture),TimeOnly.ParseExact(y,"HH:mm",CultureInfo.InvariantCulture),from,until,schedule.SlotMinutes??BookingAvailability.DefaultSlotMinutes,durationMinutes);
            if(!Fits(work.Start,work.End)&&!(work.Second&&Fits(work.Start2,work.End2)))return false;
        }
        var day=Iso(date);
        return !await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoBookings WHERE Id<>{exclude} AND Date={day} AND Status IN ('pending','accepted') AND (BusinessId={businessId} OR CustomerId={customerId}) AND Start<{end} AND End>{start}").AnyAsync(ct);
    }
    private static async Task<string?> RecordChange(WorkspaceDb db,int id,string actor,string action,string date,string start,string end,CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBookingEvents(BookingId,Actor,Action,Date,Start,End,CreatedUtc) VALUES ({id},{actor},{action},{date},{start},{end},{DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture)})",ct);
        var eventId=await db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync(ct);
        return await WorkspaceNotifications.RecordBooking(db,id,eventId,ct);
    }
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/customer/businesses/{id:int}/booking-options",async Task<IResult> (int id,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(string.IsNullOrEmpty(WorkspaceIdentity.Mobile(user)))return Results.Forbid();
            if(await Client(db,id,user,ct)==0)return Results.NotFound();
            var services=await db.Database.SqlQuery<BookingServiceOption>($"SELECT Id,Name,CategoryId,IntervalDays,(SELECT DurationMinutes FROM LocalServiceBookingDurations d WHERE d.ServiceId=s.Id) AS DurationMinutes FROM DemoServices s WHERE BusinessId={id} AND NOT EXISTS(SELECT 1 FROM LocalInactiveServices i WHERE i.ServiceId=s.Id) ORDER BY Name").ToListAsync(ct);
            return Results.Ok(new {services,schedule=await WorkspaceSchedules.Read(db,id,ct)});
        }).RequireAuthorization(p=>p.RequireRole("customer"));
        // The schedule is not availability: return only free time ranges for the consented
        // customer/business and date. The mutation still re-checks under its transaction.
        api.MapGet("/customer/businesses/{id:int}/booking-availability",async Task<IResult> (int id,DateOnly date,int? exclude,bool? slots,int? serviceId,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(string.IsNullOrEmpty(WorkspaceIdentity.Mobile(user)))return Results.Forbid();
            if(await Client(db,id,user,ct)==0)return Results.NotFound();
            var actor=Owner(user);
            if(exclude is int bookingId){
                var row=await Find(db,bookingId,ct);
                if(row is null||row.CustomerId!=actor||row.BusinessId!=id||!Active(row)||serviceId.HasValue&&serviceId.Value!=row.ServiceId)return Results.NotFound();
                serviceId??=row.ServiceId;
            }
            int? duration=null;
            if(serviceId is int requested)
            {
                if(!await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoServices s WHERE Id={requested} AND BusinessId={id} AND NOT EXISTS(SELECT 1 FROM LocalInactiveServices i WHERE i.ServiceId=s.Id)").AnyAsync(ct))return Results.NotFound();
                duration=await WorkspaceCatalog.ServiceDuration(db,requested,ct);
            }
            var now=DateTime.UtcNow.AddHours(3.5);
            var today=DateOnly.FromDateTime(now);var day=Iso(date);
            var schedule=await WorkspaceSchedules.Read(db,id,ct);
            var work=schedule.Days[((int)date.DayOfWeek+1)%7];
            if(date<today||date.Year>2100||schedule.Holidays.Contains(day)||!work.Enabled)
                return Results.Ok(Array.Empty<AvailableBookingInterval>());
            var rows=await db.Database.SqlQuery<OccupiedInterval>($"SELECT Start,End FROM DemoBookings WHERE Id<>{exclude??0} AND Date={day} AND Status IN ('pending','accepted') AND (BusinessId={id} OR CustomerId={actor})").ToListAsync(ct);
            static (TimeOnly Start,TimeOnly End) Interval(string start,string end)=>(TimeOnly.ParseExact(start,"HH:mm",CultureInfo.InvariantCulture),TimeOnly.ParseExact(end,"HH:mm",CultureInfo.InvariantCulture));
            var windows=new List<(TimeOnly Start,TimeOnly End)>{Interval(work.Start,work.End)};
            if(work.Second)windows.Add(Interval(work.Start2,work.End2));
            var free=BookingAvailability.FreeIntervals(windows,rows.Select(r=>Interval(r.Start,r.End)),[],1,date==today?now.Hour*60+now.Minute+1:0);
            return Results.Ok(slots==true?BookingAvailability.Slots(windows,free,schedule.SlotMinutes??BookingAvailability.DefaultSlotMinutes,duration):free);
        }).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapGet("/customer/bookings",async Task<IResult> (ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(string.IsNullOrEmpty(WorkspaceIdentity.Mobile(user)))return Results.Forbid();
            return Results.Ok(await db.Database.SqlQuery<BookingRow>($"SELECT q.Id,q.BusinessId,b.Name AS BusinessName,q.ServiceId,s.Name AS Service,q.Date,q.Start,q.End,q.Status,'' AS CustomerName FROM DemoBookings q JOIN DemoBusinesses b ON b.Id=q.BusinessId JOIN DemoServices s ON s.Id=q.ServiceId AND s.BusinessId=q.BusinessId WHERE q.CustomerId={Owner(user)} ORDER BY q.Date DESC,q.Start DESC,q.Id DESC").ToListAsync(ct));
        }).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapPost("/customer/bookings",async Task<IResult> (BookingInput input,ClaimsPrincipal user,WorkspaceDb db,PerTime.Api.BookingRealtimeBus realtime,CancellationToken ct)=>{
            if(string.IsNullOrEmpty(WorkspaceIdentity.Mobile(user)))return Results.Forbid();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            var client=await Client(db,input.BusinessId,user,ct);
            if(client==0||!await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoServices s WHERE Id={input.ServiceId} AND BusinessId={input.BusinessId} AND NOT EXISTS(SELECT 1 FROM LocalInactiveServices i WHERE i.ServiceId=s.Id)").AnyAsync(ct))return Results.NotFound();
            if(!await Available(db,input.BusinessId,input.Date,input.Start,input.End,0,Owner(user),ct,true,await WorkspaceCatalog.ServiceDuration(db,input.ServiceId,ct)))return Results.Conflict();
            var day=Iso(input.Date);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBookings(BusinessId,ServiceId,ClientId,CustomerId,Date,Start,End,Status) VALUES ({input.BusinessId},{input.ServiceId},{client},{Owner(user)},{day},{input.Start},{input.End},'pending')",ct);
            var id=await db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync(ct);
            var provider=await RecordChange(db,id,Owner(user),"created",day,input.Start,input.End,ct);
            await tx.CommitAsync(ct);realtime.Publish(Owner(user),provider);return Results.Ok(new {id,status="pending"});
        }).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapPost("/customer/bookings/{id:int}/reschedule",async Task<IResult> (int id,RescheduleInput input,ClaimsPrincipal user,WorkspaceDb db,PerTime.Api.BookingRealtimeBus realtime,CancellationToken ct)=>{
            if(string.IsNullOrEmpty(WorkspaceIdentity.Mobile(user)))return Results.Forbid();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            var row=await Find(db,id,ct);
            if(row is null||row.CustomerId!=Owner(user)||await Client(db,row.BusinessId,user,ct)==0)return Results.NotFound();
            if(await db.Database.SqlQuery<int>($"SELECT ServiceId AS Value FROM LocalInactiveServices WHERE ServiceId={row.ServiceId}").AnyAsync(ct))return Results.Conflict();
            if(!Active(row)||!await Available(db,row.BusinessId,input.Date,input.Start,input.End,id,Owner(user),ct,true,await WorkspaceCatalog.ServiceDuration(db,row.ServiceId,ct)))return Results.Conflict();
            var day=Iso(input.Date);
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoBookings SET Date={day},Start={input.Start},End={input.End},Status='pending' WHERE Id={id}",ct);
            var provider=await RecordChange(db,id,Owner(user),"rescheduled",day,input.Start,input.End,ct);
            await tx.CommitAsync(ct);realtime.Publish(row.CustomerId,provider);return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapPost("/customer/bookings/{id:int}/cancel",async Task<IResult> (int id,ClaimsPrincipal user,WorkspaceDb db,PerTime.Api.BookingRealtimeBus realtime,CancellationToken ct)=>{
            if(string.IsNullOrEmpty(WorkspaceIdentity.Mobile(user)))return Results.Forbid();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            var row=await Find(db,id,ct);
            if(row is null||row.CustomerId!=Owner(user))return Results.NotFound();
            if(row.Status=="cancelled")return Results.NoContent();
            if(!Active(row))return Results.Conflict();
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoBookings SET Status='cancelled' WHERE Id={id}",ct);
            var provider=await RecordChange(db,id,Owner(user),"cancelled",row.Date,row.Start,row.End,ct);
            await tx.CommitAsync(ct);realtime.Publish(row.CustomerId,provider);return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapGet("/businesses/{id:int}/bookings",async Task<IResult> (int id,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(!await Owns(db,id,user,ct))return Results.NotFound();
            return Results.Ok(await db.Database.SqlQuery<BookingRow>($"SELECT q.Id,q.BusinessId,b.Name AS BusinessName,q.ServiceId,s.Name AS Service,q.Date,q.Start,q.End,q.Status,c.Name AS CustomerName FROM DemoBookings q JOIN DemoBusinesses b ON b.Id=q.BusinessId JOIN DemoServices s ON s.Id=q.ServiceId AND s.BusinessId=q.BusinessId JOIN DemoClients c ON c.Id=q.ClientId AND c.BusinessId=q.BusinessId WHERE q.BusinessId={id} AND ({WorkspaceConsent.IsLegacyProvider(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=q.ClientId)) ORDER BY q.Date DESC,q.Start DESC,q.Id DESC").ToListAsync(ct));
        }).RequireAuthorization(p=>p.RequireRole("provider"));
        api.MapPost("/businesses/{businessId:int}/bookings/{id:int}/status",async Task<IResult> (int businessId,int id,StatusInput input,ClaimsPrincipal user,WorkspaceDb db,PerTime.Api.BookingRealtimeBus realtime,CancellationToken ct)=>{
            if(!await Owns(db,businessId,user,ct))return Results.NotFound();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            var row=await Find(db,id,ct);
            if(row is null||row.BusinessId!=businessId)return Results.NotFound();
            if(!WorkspaceConsent.IsLegacyProvider(user)&&!await db.Database.SqlQuery<int>($"SELECT q.Id AS Value FROM DemoBookings q JOIN LocalGrantedClients g ON g.ClientId=q.ClientId WHERE q.Id={id} AND q.BusinessId={businessId}").AnyAsync(ct))return Results.NotFound();
            var status=input.Status;
            if(status is not ("accepted" or "rejected" or "cancelled"))return Results.BadRequest();
            if(row.Status==status)return Results.NoContent();
            if(!Active(row)||(status!="cancelled"&&row.Status!="pending"))return Results.Conflict();
            if(status=="accepted"&&!await Available(db,businessId,DateOnly.ParseExact(row.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture),row.Start,row.End,id,row.CustomerId,ct))return Results.Conflict();
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoBookings SET Status={status} WHERE Id={id}",ct);
            var provider=await RecordChange(db,id,Owner(user),status,row.Date,row.Start,row.End,ct);
            await tx.CommitAsync(ct);realtime.Publish(row.CustomerId,provider);return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("provider"));
    }
}
