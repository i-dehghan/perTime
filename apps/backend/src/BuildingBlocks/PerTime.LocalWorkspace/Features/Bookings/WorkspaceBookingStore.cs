using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;
using PerTime.Operations.LocalAcceptance;

internal sealed class WorkspaceBookingStore(WorkspaceDb db) : ILocalBookingOperations
{
    private sealed record OccupiedInterval(string Start,string End);
    private sealed record BookingIdentity(int Id,int BusinessId,int ServiceId,string CustomerId,string Date,string Start,string End,string Status);
    public static async Task Initialize(WorkspaceDb db)
    {
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoBookings (Id INTEGER PRIMARY KEY AUTOINCREMENT, BusinessId INTEGER NOT NULL REFERENCES DemoBusinesses(Id), ServiceId INTEGER NOT NULL REFERENCES DemoServices(Id), ClientId INTEGER NOT NULL REFERENCES DemoClients(Id), CustomerId TEXT NOT NULL, Date TEXT NOT NULL, Start TEXT NOT NULL, End TEXT NOT NULL, Status TEXT NOT NULL CHECK(Status IN ('pending','accepted','rejected','cancelled')))");
        await db.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_DemoBookings_BusinessDate ON DemoBookings(BusinessId,Date,Status)");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoBookingEvents (Id INTEGER PRIMARY KEY AUTOINCREMENT, BookingId INTEGER NOT NULL REFERENCES DemoBookings(Id), Actor TEXT NOT NULL, Action TEXT NOT NULL, Date TEXT NOT NULL, Start TEXT NOT NULL, End TEXT NOT NULL, CreatedUtc TEXT NOT NULL)");
    }
    private static string Iso(DateOnly d)=>d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    private static Task<bool> Owns(WorkspaceDb db,int id,LocalBookingActor actor,CancellationToken ct)=>db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoBusinesses WHERE Id={id} AND Owner={actor.AccountId}").AnyAsync(ct);
    private static Task<int> Client(WorkspaceDb db,int id,LocalBookingActor actor,CancellationToken ct)=>db.Database.SqlQuery<int>($"SELECT m.ClientId AS Value FROM DemoClientMobiles m JOIN DemoClients c ON c.Id=m.ClientId AND c.BusinessId=m.BusinessId WHERE m.BusinessId={id} AND m.Mobile={actor.Mobile} AND ({actor.LegacyCustomer} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=m.ClientId))").SingleOrDefaultAsync(ct);
    private static Task<BookingIdentity?> Find(WorkspaceDb db,int id,CancellationToken ct)=>db.Database.SqlQuery<BookingIdentity>($"SELECT Id,BusinessId,ServiceId,CustomerId,Date,Start,End,Status FROM DemoBookings WHERE Id={id}").SingleOrDefaultAsync(ct);
    private static bool Active(BookingIdentity row)=>BookingLifecycle.IsActive(row.Status);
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
    public async Task<LocalBookingResult<LocalBookingOptions>> OptionsAsync(LocalBookingActor scope,int id,CancellationToken ct)
    {
        if(string.IsNullOrEmpty(scope.Mobile))return new(LocalBookingOutcome.Forbidden);
        if(await Client(db,id,scope,ct)==0)return new(LocalBookingOutcome.NotFound);
        var services=await db.Database.SqlQuery<LocalBookingServiceOption>($"SELECT Id,Name,CategoryId,IntervalDays,(SELECT DurationMinutes FROM LocalServiceBookingDurations d WHERE d.ServiceId=s.Id) AS DurationMinutes FROM DemoServices s WHERE BusinessId={id} AND NOT EXISTS(SELECT 1 FROM LocalInactiveServices i WHERE i.ServiceId=s.Id) ORDER BY Name").ToListAsync(ct);
        var schedule=await WorkspaceSchedules.Read(db,id,ct);
        return new(LocalBookingOutcome.Ok,new(services,new(schedule.Days.Select(d=>new LocalBookingWorkDay(d.Enabled,d.Start,d.End,d.Second,d.Start2,d.End2)).ToArray(),schedule.Holidays,schedule.SlotMinutes)));
    }
    public async Task<LocalBookingResult<IReadOnlyList<AvailableBookingInterval>>> AvailabilityAsync(LocalBookingActor scope,int id,DateOnly date,int? exclude,bool? slots,int? serviceId,CancellationToken ct)
    {
        if(string.IsNullOrEmpty(scope.Mobile))return new(LocalBookingOutcome.Forbidden);
        if(await Client(db,id,scope,ct)==0)return new(LocalBookingOutcome.NotFound);
        var actor=scope.AccountId;
        if(exclude is int bookingId){
            var row=await Find(db,bookingId,ct);
            if(row is null||row.CustomerId!=actor||row.BusinessId!=id||!Active(row)||serviceId.HasValue&&serviceId.Value!=row.ServiceId)return new(LocalBookingOutcome.NotFound);
            serviceId??=row.ServiceId;
        }
        int? duration=null;
        if(serviceId is int requested)
        {
            if(!await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoServices s WHERE Id={requested} AND BusinessId={id} AND NOT EXISTS(SELECT 1 FROM LocalInactiveServices i WHERE i.ServiceId=s.Id)").AnyAsync(ct))return new(LocalBookingOutcome.NotFound);
            duration=await WorkspaceCatalog.ServiceDuration(db,requested,ct);
        }
        var now=DateTime.UtcNow.AddHours(3.5);
        var today=DateOnly.FromDateTime(now);var day=Iso(date);
        var schedule=await WorkspaceSchedules.Read(db,id,ct);
        var work=schedule.Days[((int)date.DayOfWeek+1)%7];
        if(date<today||date.Year>2100||schedule.Holidays.Contains(day)||!work.Enabled)
            return new(LocalBookingOutcome.Ok,Array.Empty<AvailableBookingInterval>());
        var rows=await db.Database.SqlQuery<OccupiedInterval>($"SELECT Start,End FROM DemoBookings WHERE Id<>{exclude??0} AND Date={day} AND Status IN ('pending','accepted') AND (BusinessId={id} OR CustomerId={actor})").ToListAsync(ct);
        static (TimeOnly Start,TimeOnly End) Interval(string start,string end)=>(TimeOnly.ParseExact(start,"HH:mm",CultureInfo.InvariantCulture),TimeOnly.ParseExact(end,"HH:mm",CultureInfo.InvariantCulture));
        var windows=new List<(TimeOnly Start,TimeOnly End)>{Interval(work.Start,work.End)};
        if(work.Second)windows.Add(Interval(work.Start2,work.End2));
        var free=BookingAvailability.FreeIntervals(windows,rows.Select(r=>Interval(r.Start,r.End)),[],1,date==today?now.Hour*60+now.Minute+1:0);
        return new(LocalBookingOutcome.Ok,slots==true?BookingAvailability.Slots(windows,free,schedule.SlotMinutes??BookingAvailability.DefaultSlotMinutes,duration):free);
    }
    public async Task<LocalBookingResult<IReadOnlyList<LocalBookingRow>>> CustomerBookingsAsync(LocalBookingActor scope,CancellationToken ct)
    {
        if(string.IsNullOrEmpty(scope.Mobile))return new(LocalBookingOutcome.Forbidden);
        return new(LocalBookingOutcome.Ok,await db.Database.SqlQuery<LocalBookingRow>($"SELECT q.Id,q.BusinessId,b.Name AS BusinessName,q.ServiceId,s.Name AS Service,q.Date,q.Start,q.End,q.Status,'' AS CustomerName FROM DemoBookings q JOIN DemoBusinesses b ON b.Id=q.BusinessId JOIN DemoServices s ON s.Id=q.ServiceId AND s.BusinessId=q.BusinessId WHERE q.CustomerId={scope.AccountId} ORDER BY q.Date DESC,q.Start DESC,q.Id DESC").ToListAsync(ct));
    }
    public async Task<LocalBookingResult<LocalBookingCreated>> CreateAsync(LocalBookingActor scope,LocalBookingInput input,CancellationToken ct)
    {
        if(string.IsNullOrEmpty(scope.Mobile))return new(LocalBookingOutcome.Forbidden);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var client=await Client(db,input.BusinessId,scope,ct);
        if(client==0||!await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoServices s WHERE Id={input.ServiceId} AND BusinessId={input.BusinessId} AND NOT EXISTS(SELECT 1 FROM LocalInactiveServices i WHERE i.ServiceId=s.Id)").AnyAsync(ct))return new(LocalBookingOutcome.NotFound);
        if(!await Available(db,input.BusinessId,input.Date,input.Start,input.End,0,scope.AccountId,ct,true,await WorkspaceCatalog.ServiceDuration(db,input.ServiceId,ct)))return new(LocalBookingOutcome.Conflict);
        var day=Iso(input.Date);
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBookings(BusinessId,ServiceId,ClientId,CustomerId,Date,Start,End,Status) VALUES ({input.BusinessId},{input.ServiceId},{client},{scope.AccountId},{day},{input.Start},{input.End},'pending')",ct);
        var id=await db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync(ct);
        var provider=await RecordChange(db,id,scope.AccountId,"created",day,input.Start,input.End,ct);
        await tx.CommitAsync(ct);return new(LocalBookingOutcome.Ok,new(id,"pending"),new(scope.AccountId,provider));
    }
    public async Task<LocalBookingResult<LocalBookingUnit>> RescheduleAsync(LocalBookingActor scope,int id,LocalBookingReschedule input,CancellationToken ct)
    {
        if(string.IsNullOrEmpty(scope.Mobile))return new(LocalBookingOutcome.Forbidden);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var row=await Find(db,id,ct);
        if(row is null||row.CustomerId!=scope.AccountId||await Client(db,row.BusinessId,scope,ct)==0)return new(LocalBookingOutcome.NotFound);
        if(await db.Database.SqlQuery<int>($"SELECT ServiceId AS Value FROM LocalInactiveServices WHERE ServiceId={row.ServiceId}").AnyAsync(ct))return new(LocalBookingOutcome.Conflict);
        var transition=BookingLifecycle.Evaluate(row.Status,false,"rescheduled",hasRescheduleSlot:true);
        if(transition.Outcome!=BookingTransitionOutcome.Change||!await Available(db,row.BusinessId,input.Date,input.Start,input.End,id,scope.AccountId,ct,true,await WorkspaceCatalog.ServiceDuration(db,row.ServiceId,ct)))return new(LocalBookingOutcome.Conflict);
        var day=Iso(input.Date);
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoBookings SET Date={day},Start={input.Start},End={input.End},Status={transition.NextStatus!} WHERE Id={id}",ct);
        var provider=await RecordChange(db,id,scope.AccountId,"rescheduled",day,input.Start,input.End,ct);
        await tx.CommitAsync(ct);return new(LocalBookingOutcome.NoContent,Change:new(row.CustomerId,provider));
    }
    public async Task<LocalBookingResult<LocalBookingUnit>> CancelAsync(LocalBookingActor scope,int id,CancellationToken ct)
    {
        if(string.IsNullOrEmpty(scope.Mobile))return new(LocalBookingOutcome.Forbidden);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var row=await Find(db,id,ct);
        if(row is null||row.CustomerId!=scope.AccountId)return new(LocalBookingOutcome.NotFound);
        var transition=BookingLifecycle.Evaluate(row.Status,false,"cancelled");
        if(transition.Outcome==BookingTransitionOutcome.Unchanged)return new(LocalBookingOutcome.NoContent);
        if(transition.Outcome!=BookingTransitionOutcome.Change)return new(LocalBookingOutcome.Conflict);
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoBookings SET Status={transition.NextStatus!} WHERE Id={id}",ct);
        var provider=await RecordChange(db,id,scope.AccountId,"cancelled",row.Date,row.Start,row.End,ct);
        await tx.CommitAsync(ct);return new(LocalBookingOutcome.NoContent,Change:new(row.CustomerId,provider));
    }
    public async Task<LocalBookingResult<IReadOnlyList<LocalBookingRow>>> ProviderBookingsAsync(LocalBookingActor scope,int id,CancellationToken ct)
    {
        if(!await Owns(db,id,scope,ct))return new(LocalBookingOutcome.NotFound);
        return new(LocalBookingOutcome.Ok,await db.Database.SqlQuery<LocalBookingRow>($"SELECT q.Id,q.BusinessId,b.Name AS BusinessName,q.ServiceId,s.Name AS Service,q.Date,q.Start,q.End,q.Status,c.Name AS CustomerName FROM DemoBookings q JOIN DemoBusinesses b ON b.Id=q.BusinessId JOIN DemoServices s ON s.Id=q.ServiceId AND s.BusinessId=q.BusinessId JOIN DemoClients c ON c.Id=q.ClientId AND c.BusinessId=q.BusinessId WHERE q.BusinessId={id} AND ({scope.LegacyProvider} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=q.ClientId)) ORDER BY q.Date DESC,q.Start DESC,q.Id DESC").ToListAsync(ct));
    }
    public async Task<LocalBookingResult<LocalBookingUnit>> ChangeStatusAsync(LocalBookingActor scope,int businessId,int id,LocalBookingStatus input,CancellationToken ct)
    {
        if(!await Owns(db,businessId,scope,ct))return new(LocalBookingOutcome.NotFound);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var row=await Find(db,id,ct);
        if(row is null||row.BusinessId!=businessId)return new(LocalBookingOutcome.NotFound);
        if(!scope.LegacyProvider&&!await db.Database.SqlQuery<int>($"SELECT q.Id AS Value FROM DemoBookings q JOIN LocalGrantedClients g ON g.ClientId=q.ClientId WHERE q.Id={id} AND q.BusinessId={businessId}").AnyAsync(ct))return new(LocalBookingOutcome.NotFound);
        var status=input.Status;
        var transition=BookingLifecycle.Evaluate(row.Status,true,status);
        if(transition.Outcome==BookingTransitionOutcome.Invalid)return new(LocalBookingOutcome.Invalid);
        if(transition.Outcome==BookingTransitionOutcome.Unchanged)return new(LocalBookingOutcome.NoContent);
        if(transition.Outcome!=BookingTransitionOutcome.Change)return new(LocalBookingOutcome.Conflict);
        if(transition.RequiresAvailability&&!await Available(db,businessId,DateOnly.ParseExact(row.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture),row.Start,row.End,id,row.CustomerId,ct))return new(LocalBookingOutcome.Conflict);
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoBookings SET Status={transition.NextStatus!} WHERE Id={id}",ct);
        var provider=await RecordChange(db,id,scope.AccountId,status!,row.Date,row.Start,row.End,ct);
        await tx.CommitAsync(ct);return new(LocalBookingOutcome.NoContent,Change:new(row.CustomerId,provider));
    }
}
