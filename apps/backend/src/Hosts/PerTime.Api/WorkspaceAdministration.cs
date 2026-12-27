using System.Globalization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using PerTime.Identity;
using PerTime.Operations;

internal static class WorkspaceAdministration
{
    internal sealed record DefaultReminder(int Days);
    private sealed record CountRow(string Label,int Total);
    private sealed record SeriesRow(string Date,int Total);
    private sealed record Entry(int Id,string Name,string Detail,string Status,string Date);
    private sealed record CategoryInput(string? Name);
    private sealed record ServiceInput(string? Name,int IntervalDays,string? RecurrenceUnit=null);
    private sealed record TemporalEntry(int Id,string Name,string Detail,string Status,string Date,string RecurrenceUnit);
    private sealed record FieldEdit(string? Label,bool Required,string[]? Options);
    private sealed record BusinessInput(string? Name,int CategoryId,string? OwnerMobile,string? Province,string? City,string? Address);
    private sealed record BusinessRecord(int Id,string Name,int? CategoryId,string CategoryName,string OwnerName,string OwnerHint,string Province,string City,string Address,string Status,int ActiveServices);
    private sealed record ProviderAccount(string Id,string DisplayName);
    public static Task<int> Initialize(WorkspaceDb db)=>db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoAdminSettings (Id INTEGER PRIMARY KEY CHECK(Id=1), ReminderDays INTEGER NOT NULL CHECK(ReminderDays BETWEEN 1 AND 30))");
    internal static async Task<int> ReminderDays(WorkspaceDb db,CancellationToken ct){var days=await db.Database.SqlQueryRaw<int>("SELECT ReminderDays AS Value FROM DemoAdminSettings WHERE Id=1").SingleOrDefaultAsync(ct);return days>=1?days:3;}
    private static Task<int> Count(WorkspaceDb db,string sql,CancellationToken ct)=>db.Database.SqlQueryRaw<int>(sql).SingleAsync(ct);
    private static bool Valid(string? s)=>!string.IsNullOrWhiteSpace(s)&&s.Length<=120;
    private static string Iso(DateOnly d)=>d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    private const string BookingList="SELECT q.Id,s.Name AS Name,b.Name AS Detail,q.Status,q.Date FROM DemoBookings q JOIN DemoBusinesses b ON b.Id=q.BusinessId JOIN DemoServices s ON s.Id=q.ServiceId AND s.BusinessId=q.BusinessId ORDER BY q.Date DESC,q.Id DESC";
    public static void Map(RouteGroupBuilder api)
    {
        var admin=api.MapGroup("/admin").RequireAuthorization(p=>p.RequireRole("admin"));
        admin.MapGet("/summary",async (WorkspaceDb db,CancellationToken ct)=>{
            var customers=await Count(db,"SELECT COUNT(*) AS Value FROM DemoClients",ct);
            var businesses=await Count(db,"SELECT COUNT(*) AS Value FROM DemoBusinesses",ct);
            var visits=await Count(db,"SELECT COUNT(*) AS Value FROM DemoClientVisits",ct);
            var bookings=await Count(db,"SELECT COUNT(*) AS Value FROM DemoBookings",ct);
            var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3.5));var start=Iso(today.AddDays(-6));var end=Iso(today);
            var visitDays=await db.Database.SqlQuery<SeriesRow>($"SELECT Date,COUNT(*) AS Total FROM DemoClientVisits WHERE Date>={start} AND Date<={end} GROUP BY Date").ToListAsync(ct);
            var bookingDays=await db.Database.SqlQuery<SeriesRow>($"SELECT Date,COUNT(*) AS Total FROM DemoBookings WHERE Date>={start} AND Date<={end} GROUP BY Date").ToListAsync(ct);
            var series=Enumerable.Range(0,7).Select(i=>Iso(today.AddDays(i-6))).Select(d=>new {date=d,visits=visitDays.FirstOrDefault(x=>x.Date==d)?.Total??0,bookings=bookingDays.FirstOrDefault(x=>x.Date==d)?.Total??0});
            var statuses=await db.Database.SqlQueryRaw<CountRow>("SELECT Status AS Label,COUNT(*) AS Total FROM DemoBookings GROUP BY Status").ToListAsync(ct);
            var cities=await db.Database.SqlQueryRaw<CountRow>("SELECT COALESCE(NULLIF(p.City,''),'نامشخص') AS Label,COUNT(*) AS Total FROM DemoBusinesses b LEFT JOIN DemoBusinessProfiles p ON p.BusinessId=b.Id GROUP BY COALESCE(NULLIF(p.City,''),'نامشخص') ORDER BY Total DESC LIMIT 10").ToListAsync(ct);
            var recent=await db.Database.SqlQueryRaw<Entry>(BookingList+" LIMIT 8").ToListAsync(ct);
            return Results.Ok(new {customers,businesses,visits,bookings,series,statuses,cities,recent});
        });
        admin.MapGet("/records/{kind}",async Task<IResult> (string kind,WorkspaceDb db,CancellationToken ct)=>{
            if(kind=="services")return Results.Ok(await db.Database.SqlQueryRaw<TemporalEntry>("SELECT s.Id,s.Name,b.Name AS Detail,CAST(s.IntervalDays AS TEXT) AS Status,'' AS Date,COALESCE((SELECT rr.RecurrenceUnit FROM LocalServiceRecurrences rr WHERE rr.ServiceId=s.Id),'day') AS RecurrenceUnit FROM DemoServices s JOIN DemoBusinesses b ON b.Id=s.BusinessId ORDER BY s.Id DESC LIMIT 250").ToListAsync(ct));
            var sql=kind switch{
                "users"=>"SELECT c.Id,c.Name,b.Name AS Detail,'customer' AS Status,'' AS Date FROM DemoClients c JOIN DemoBusinesses b ON b.Id=c.BusinessId ORDER BY c.Id DESC LIMIT 250",
                "businesses"=>"SELECT b.Id,b.Name,COALESCE(p.City,'') AS Detail,CASE WHEN p.CategoryId IS NULL THEN 'incomplete' ELSE 'registered' END AS Status,'' AS Date FROM DemoBusinesses b LEFT JOIN DemoBusinessProfiles p ON p.BusinessId=b.Id LEFT JOIN DemoCategories c ON c.Id=p.CategoryId ORDER BY b.Id DESC LIMIT 250",
                "visits"=>"SELECT v.Id,v.Service AS Name,b.Name AS Detail,'registered' AS Status,v.Date FROM DemoClientVisits v JOIN DemoBusinesses b ON b.Id=v.BusinessId ORDER BY v.Date DESC,v.Id DESC LIMIT 250",
                "bookings"=>BookingList+" LIMIT 250",
                "notifications"=>"SELECT n.Id,n.Service AS Name,n.BusinessName AS Detail,n.Action AS Status,n.Date FROM DemoNotifications n ORDER BY n.Id DESC LIMIT 250",
                _=>null
            };
            return sql is null?Results.NotFound():Results.Ok(await db.Database.SqlQueryRaw<Entry>(sql).ToListAsync(ct));
        });
#if LOCAL_ACCEPTANCE
        // Administrative creation assigns a real, existing local provider; ownership cannot be transferred.
        // Do not expose full owner phone numbers in the administrative list.
        admin.MapGet("/businesses",async Task<IResult> (ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(!Guid.TryParse(WorkspaceIdentity.Owner(user),out _))return Results.NotFound();
            var records=await db.Database.SqlQueryRaw<BusinessRecord>("""
                SELECT b.Id,b.Name,p.CategoryId,COALESCE(c.Name,'') AS CategoryName,
                       COALESCE(a.DisplayName,'') AS OwnerName,CASE WHEN a.Mobile IS NULL THEN '' ELSE '••••'||substr(a.Mobile,-4) END AS OwnerHint,
                       COALESCE(p.Province,'') AS Province,COALESCE(p.City,'') AS City,COALESCE(p.Address,'') AS Address,
                       CASE WHEN p.CategoryId IS NULL THEN 'incomplete' ELSE 'registered' END AS Status,
                       (SELECT COUNT(*) FROM DemoServices s WHERE s.BusinessId=b.Id AND NOT EXISTS(SELECT 1 FROM LocalInactiveServices i WHERE i.ServiceId=s.Id)) AS ActiveServices
                FROM DemoBusinesses b LEFT JOIN DemoBusinessProfiles p ON p.BusinessId=b.Id
                LEFT JOIN DemoCategories c ON c.Id=p.CategoryId LEFT JOIN LocalAcceptanceAccounts a ON a.Id=b.Owner
                ORDER BY b.Id DESC LIMIT 250
                """).ToListAsync(ct);
            return Results.Ok(records);
        });
        admin.MapPost("/businesses",(BusinessInput input,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>SaveBusiness(null,input,user,db,ct));
        admin.MapPost("/businesses/{id:int}",(int id,BusinessInput input,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>SaveBusiness(id,input,user,db,ct));
#endif
        admin.MapPost("/categories/{id:int}",async Task<IResult> (int id,CategoryInput input,WorkspaceDb db,CancellationToken ct)=>{
            if(!Valid(input.Name))return Results.BadRequest();
            var name=input.Name!.Trim();
            if(await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoCategories WHERE Name={name} AND Id<>{id}").AnyAsync(ct))return Results.Conflict();
            var changed=await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoCategories SET Name={name} WHERE Id={id}",ct);
            return changed==0?Results.NotFound():Results.NoContent();
        });
        admin.MapPost("/fields/{id:int}",async Task<IResult> (int id,FieldEdit input,WorkspaceDb db,CancellationToken ct)=>{
            if(!Valid(input.Label))return Results.BadRequest();
            var current=await db.Database.SqlQuery<WorkspaceCatalog.FieldRow>($"SELECT Id,CategoryId,Label,Type,Required,OptionsJson FROM DemoFieldDefinitions WHERE Id={id}").SingleOrDefaultAsync(ct);
            if(current is null)return Results.NotFound();
            var options=input.Options??[];if(options.Length>30||options.Any(x=>!Valid(x))||options.Distinct().Count()!=options.Length||(current.Type=="select"?options.Length<2:options.Length!=0))return Results.BadRequest();
            var label=input.Label!.Trim();
            if(await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoFieldDefinitions WHERE CategoryId={current.CategoryId} AND Label={label} AND Id<>{id}").AnyAsync(ct))return Results.Conflict();
            var json=System.Text.Json.JsonSerializer.Serialize(options);
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoFieldDefinitions SET Label={label},Required={input.Required},OptionsJson={json} WHERE Id={id}",ct);
            return Results.NoContent();
        });
        admin.MapPost("/services/{id:int}",async Task<IResult> (int id,ServiceInput input,WorkspaceDb db,CancellationToken ct)=>{
            if(!Valid(input.Name)||input.IntervalDays is <1 or >3650)return Results.BadRequest();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            var prior=await db.Database.SqlQuery<int>($"SELECT IntervalDays AS Value FROM DemoServices WHERE Id={id}").SingleOrDefaultAsync(ct);
            if(prior==0)return Results.NotFound();
            var unit=await WorkspaceCatalog.ServiceUnit(db,id,ct);
            if(input.RecurrenceUnit is null&&unit!=ServiceRecurrence.Day&&prior!=input.IntervalDays||
               ServiceRecurrence.Create(input.IntervalDays,input.RecurrenceUnit??unit) is not { } recurrence)return Results.BadRequest();
            var changed=await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoServices SET Name={input.Name!.Trim()},IntervalDays={recurrence.Count} WHERE Id={id}",ct);
            if(changed==0)return Results.NotFound();
            await WorkspaceCatalog.SaveServiceUnit(db,id,recurrence.Unit,ct);
            await tx.CommitAsync(ct);return Results.NoContent();
        });
        admin.MapGet("/reminder-default",async (WorkspaceDb db,CancellationToken ct)=>new DefaultReminder(await ReminderDays(db,ct)));
        admin.MapPost("/reminder-default",async Task<IResult> (DefaultReminder input,WorkspaceDb db,CancellationToken ct)=>{
            if(input.Days is <1 or >30)return Results.BadRequest();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoAdminSettings(Id,ReminderDays) VALUES (1,{input.Days}) ON CONFLICT(Id) DO UPDATE SET ReminderDays=excluded.ReminderDays",ct);
            return Results.NoContent();
        });
    }
#if LOCAL_ACCEPTANCE
    private static async Task<IResult> SaveBusiness(int? id,BusinessInput input,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)
    {
        if(!Guid.TryParse(WorkspaceIdentity.Owner(user),out _))return Results.NotFound();
        if(!Valid(input.Name)||input.Name!.Any(char.IsControl)||input.Province?.Length>120||input.City?.Length>120||input.Address?.Length>500||
            new[]{input.Province,input.City,input.Address}.Any(v=>v?.Any(char.IsControl)==true))return Results.BadRequest();
        if(!await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoCategories WHERE Id={input.CategoryId}").AnyAsync(ct))return Results.BadRequest();
        var name=input.Name!.Trim();var province=input.Province?.Trim()??"";var city=input.City?.Trim()??"";var address=input.Address?.Trim()??"";
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        string owner,first,last;int business;
        if(id is int existing)
        {
            owner=await db.Database.SqlQuery<string>($"SELECT Owner AS Value FROM DemoBusinesses WHERE Id={existing}").SingleOrDefaultAsync(ct)??"";
            if(owner.Length==0)return Results.NotFound();
            // An edit may never move customer data to another owner.
            if(!string.IsNullOrWhiteSpace(input.OwnerMobile))return Results.BadRequest();
            if(await db.Database.SqlQuery<int>($"SELECT s.Id AS Value FROM DemoServices s WHERE s.BusinessId={existing} AND s.CategoryId<>{input.CategoryId} AND NOT EXISTS(SELECT 1 FROM LocalInactiveServices i WHERE i.ServiceId=s.Id)").AnyAsync(ct))return Results.Conflict();
            if(await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoBusinesses WHERE Owner={owner} AND Name={name} AND Id<>{existing}").AnyAsync(ct))return Results.Conflict();
            business=existing;
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoBusinesses SET Name={name} WHERE Id={business}",ct);
            first="";last="";
        }
        else
        {
            if(!IranianMobileNumber.TryParse(input.OwnerMobile,out var phone))return Results.BadRequest();
            // A successful provider OTP or an already established local ownership is required.
            // No account creation, role assignment or SMS occurs through admin business creation.
            var canonical=phone.CanonicalValue;
            var account=await db.Database.SqlQuery<ProviderAccount>($"SELECT a.Id,a.DisplayName FROM LocalAcceptanceAccounts a WHERE a.Mobile={canonical} AND (EXISTS(SELECT 1 FROM LocalVerifiedProviders v WHERE v.AccountId=a.Id) OR EXISTS(SELECT 1 FROM DemoBusinesses b WHERE b.Owner=a.Id))").SingleOrDefaultAsync(ct);
            if(account is null)return Results.NotFound();
            owner=account.Id;
            if(await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoBusinesses WHERE Owner={owner} AND Name={name}").AnyAsync(ct))return Results.Conflict();
            var names=account.DisplayName.Split(' ',2,StringSplitOptions.RemoveEmptyEntries);
            first=names.FirstOrDefault()??"";last=names.Length>1?names[1]:"";
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBusinesses(Owner,Name) VALUES({owner},{name})",ct);
            business=await db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync(ct);
        }
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBusinessProfiles(BusinessId,FirstName,LastName,Province,City,Address,CategoryId) VALUES({business},{first},{last},{province},{city},{address},{input.CategoryId}) ON CONFLICT(BusinessId) DO UPDATE SET Province=excluded.Province,City=excluded.City,Address=excluded.Address,CategoryId=excluded.CategoryId",ct);
        await tx.CommitAsync(ct);return Results.Ok(new{id=business});
    }
#endif

}
