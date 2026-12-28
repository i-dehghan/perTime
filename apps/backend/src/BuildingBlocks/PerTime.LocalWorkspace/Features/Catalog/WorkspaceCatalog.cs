using System.Text.Json;
using PerTime.Operations;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

// Isolated development catalog; existing demo visit tables remain untouched.
internal static class WorkspaceCatalog
{
    public static async Task Initialize(WorkspaceDb db)
    {
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoCategories (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE)");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoBusinesses (Id INTEGER PRIMARY KEY AUTOINCREMENT, Owner TEXT NOT NULL, Name TEXT NOT NULL)");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoBusinessProfiles (BusinessId INTEGER PRIMARY KEY REFERENCES DemoBusinesses(Id), FirstName TEXT NOT NULL, LastName TEXT NOT NULL, Province TEXT NOT NULL, City TEXT NOT NULL, Address TEXT NOT NULL, Latitude REAL NULL, Longitude REAL NULL, CategoryId INTEGER NULL REFERENCES DemoCategories(Id))");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoClients (Id INTEGER PRIMARY KEY AUTOINCREMENT, BusinessId INTEGER NOT NULL REFERENCES DemoBusinesses(Id), Name TEXT NOT NULL)");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoServices (Id INTEGER PRIMARY KEY AUTOINCREMENT, BusinessId INTEGER NOT NULL REFERENCES DemoBusinesses(Id), CategoryId INTEGER NOT NULL REFERENCES DemoCategories(Id), Name TEXT NOT NULL, IntervalDays INTEGER NOT NULL CHECK(IntervalDays BETWEEN 1 AND 3650))");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS LocalServiceRecurrences (ServiceId INTEGER PRIMARY KEY REFERENCES DemoServices(Id), RecurrenceUnit TEXT NOT NULL CHECK(RecurrenceUnit IN ('hour','day','month','year')))");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS LocalServiceBookingDurations (ServiceId INTEGER PRIMARY KEY REFERENCES DemoServices(Id), DurationMinutes INTEGER NULL CHECK(DurationMinutes IS NULL OR DurationMinutes BETWEEN 5 AND 240))");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS LocalInactiveServices (ServiceId INTEGER PRIMARY KEY REFERENCES DemoServices(Id))");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS LocalServiceVisitFields (Id INTEGER PRIMARY KEY AUTOINCREMENT, ServiceId INTEGER NOT NULL REFERENCES DemoServices(Id), Label TEXT NOT NULL, Type TEXT NOT NULL CHECK(Type IN ('text','number','select')), OptionsJson TEXT NOT NULL, IsActive INTEGER NOT NULL DEFAULT 1 CHECK(IsActive IN (0,1)), UNIQUE(ServiceId,Label))");

        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoClientMobiles (ClientId INTEGER PRIMARY KEY REFERENCES DemoClients(Id), BusinessId INTEGER NOT NULL REFERENCES DemoBusinesses(Id), Mobile TEXT NOT NULL, UNIQUE(BusinessId,Mobile))");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoClientVisits (Id INTEGER PRIMARY KEY AUTOINCREMENT, BusinessId INTEGER NOT NULL REFERENCES DemoBusinesses(Id), ClientId INTEGER NOT NULL REFERENCES DemoClients(Id), ServiceId INTEGER NOT NULL REFERENCES DemoServices(Id), CategoryId INTEGER NOT NULL, Service TEXT NOT NULL, Date TEXT NOT NULL, BaseDue TEXT NOT NULL, NextDate TEXT NOT NULL, Note TEXT NOT NULL)");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS LocalVisitRecurrences (VisitId INTEGER PRIMARY KEY REFERENCES DemoClientVisits(Id), RecurrenceCount INTEGER NOT NULL CHECK(RecurrenceCount BETWEEN 1 AND 3650), RecurrenceUnit TEXT NOT NULL CHECK(RecurrenceUnit IN ('hour','day','month','year')), VisitedAtUtc TEXT NULL, BaseDueAtUtc TEXT NULL, ProviderDueAtUtc TEXT NULL)");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoFieldDefinitions (Id INTEGER PRIMARY KEY AUTOINCREMENT, CategoryId INTEGER NOT NULL REFERENCES DemoCategories(Id), Label TEXT NOT NULL, Type TEXT NOT NULL, Required INTEGER NOT NULL, OptionsJson TEXT NOT NULL, UNIQUE(CategoryId,Label))");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoVisitFields (VisitId INTEGER PRIMARY KEY REFERENCES DemoClientVisits(Id), SnapshotJson TEXT NOT NULL)");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoCustomerBusinessSettings (CustomerId TEXT NOT NULL, BusinessId INTEGER NOT NULL REFERENCES DemoBusinesses(Id), Enabled INTEGER NOT NULL CHECK(Enabled IN (0,1)), PRIMARY KEY(CustomerId,BusinessId))");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoCustomerWeekdays (CustomerId TEXT NOT NULL, BusinessId INTEGER NOT NULL REFERENCES DemoBusinesses(Id), Weekdays INTEGER NOT NULL CHECK(Weekdays BETWEEN 0 AND 127), PRIMARY KEY(CustomerId,BusinessId))");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoCustomerDueOverrides (CustomerId TEXT NOT NULL, VisitId INTEGER NOT NULL REFERENCES DemoClientVisits(Id), OverrideDate TEXT NULL, PRIMARY KEY(CustomerId,VisitId))");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS LocalGrantedClients (ClientId INTEGER PRIMARY KEY REFERENCES DemoClients(Id))");
    }
    private sealed record DurationSetting(int? DurationMinutes);
    internal static async Task<int?> ServiceDuration(WorkspaceDb db,int serviceId,CancellationToken ct)=>
        (await db.Database.SqlQuery<DurationSetting>($"SELECT DurationMinutes FROM LocalServiceBookingDurations WHERE ServiceId={serviceId}").SingleOrDefaultAsync(ct))?.DurationMinutes;
    private static Task<int> SaveDuration(WorkspaceDb db,int serviceId,int duration,CancellationToken ct)
    {
        int? configured=duration==0?null:duration;
        return db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalServiceBookingDurations(ServiceId,DurationMinutes) VALUES({serviceId},{configured}) ON CONFLICT(ServiceId) DO UPDATE SET DurationMinutes=excluded.DurationMinutes",ct);
    }
    private static bool Valid(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 120;
    private static string Owner(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier)!;
    public static void Map(RouteGroupBuilder api)
    {
        // The existing demo login represents one synthetic identity only. Never accept a mobile from the caller.
        api.MapGet("/customer/businesses", async Task<IResult> (ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => {
            if (string.IsNullOrEmpty(WorkspaceIdentity.Mobile(user))) return Results.Forbid();
            var businesses = await db.Database.SqlQuery<CustomerBusinessRow>($"""
                SELECT b.Id,b.Name,COALESCE(p.CategoryId,0) AS CategoryId,COALESCE(cat.Name,'') AS CategoryName,
                       COALESCE(p.City,'') AS City,COALESCE(p.Address,'') AS Address,COALESCE(s.Enabled,1) AS Enabled, COALESCE(w.Weekdays,0) AS Weekdays,EXISTS(SELECT 1 FROM LocalBusinessPhotos img WHERE img.BusinessId=b.Id) AS HasPhoto,p.Latitude,p.Longitude
                FROM DemoBusinesses b JOIN DemoClientMobiles m ON m.BusinessId=b.Id
                JOIN DemoClients c ON c.Id=m.ClientId AND c.BusinessId=b.Id
                LEFT JOIN DemoBusinessProfiles p ON p.BusinessId=b.Id
                LEFT JOIN DemoCategories cat ON cat.Id=p.CategoryId
                LEFT JOIN DemoCustomerBusinessSettings s ON s.BusinessId=b.Id AND s.CustomerId={Owner(user)}
                LEFT JOIN DemoCustomerWeekdays w ON w.BusinessId=b.Id AND w.CustomerId={Owner(user)}
                WHERE m.Mobile={WorkspaceIdentity.Mobile(user)} AND ({WorkspaceIdentity.IsLegacy(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=m.ClientId)) ORDER BY b.Name,b.Id
                """).ToListAsync(ct);
            var visits = await db.Database.SqlQuery<CustomerHistoryRow>($"""
                SELECT v.Id,v.BusinessId,v.ServiceId,v.Service,v.Date,v.BaseDue,v.NextDate,COALESCE(f.SnapshotJson,'[]') AS SnapshotJson, o.OverrideDate,rr.RecurrenceCount,rr.RecurrenceUnit,rr.VisitedAtUtc,rr.BaseDueAtUtc,rr.ProviderDueAtUtc
                FROM DemoClientVisits v JOIN DemoClientMobiles m ON m.ClientId=v.ClientId AND m.BusinessId=v.BusinessId
                JOIN DemoClients c ON c.Id=m.ClientId AND c.BusinessId=m.BusinessId
                LEFT JOIN DemoVisitFields f ON f.VisitId=v.Id
                LEFT JOIN LocalVisitRecurrences rr ON rr.VisitId=v.Id
                LEFT JOIN DemoCustomerDueOverrides o ON o.VisitId=v.Id AND o.CustomerId={Owner(user)}
                WHERE m.Mobile={WorkspaceIdentity.Mobile(user)} AND ({WorkspaceIdentity.IsLegacy(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=m.ClientId)) ORDER BY v.Date DESC,v.Id DESC
                """).ToListAsync(ct);
            var weekdays = businesses.ToDictionary(b=>b.Id,b=>b.Weekdays);
            return Results.Ok(new { businesses, visits=visits.Select(v => {
                var suggested = WorkspaceSchedule.Suggest(DateOnly.ParseExact(v.NextDate,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),weekdays.GetValueOrDefault(v.BusinessId)).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
                var manual = v.OverrideDate is not null && string.CompareOrdinal(v.OverrideDate,v.Date)>0 ? v.OverrideDate : null;
                var suggestedAt = v.ProviderDueAtUtc is { } due ? ServiceRecurrence.MoveToDate(due,DateOnly.ParseExact(suggested,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture))??due : (DateTimeOffset?)null;
                var effectiveAt = suggestedAt is { } exact && manual is not null ? ServiceRecurrence.MoveToDate(exact,DateOnly.ParseExact(manual,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture))??exact : suggestedAt;
                return new { v.Id,v.BusinessId,v.ServiceId,v.Service,v.Date,v.BaseDue,v.NextDate,v.RecurrenceCount,v.RecurrenceUnit,v.VisitedAtUtc,v.BaseDueAtUtc,v.ProviderDueAtUtc,SuggestedDueAtUtc=suggestedAt,EffectiveDueAtUtc=effectiveAt,SuggestedDue=suggested,CustomerOverride=manual,EffectiveDue=manual??suggested,CustomFields=ReadSnapshots(v.SnapshotJson).Select(f=>new { f.Id,f.Label,f.Value }) };
            }) });
        }).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapPost("/customer/businesses/{id:int}/enabled", async Task<IResult> (int id, CustomerEnabledInput input, ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => {
            if (string.IsNullOrEmpty(WorkspaceIdentity.Mobile(user))) return Results.Forbid();
            if (input.Enabled is not bool enabled) return Results.BadRequest();
            if (!await db.Database.SqlQuery<int>($"SELECT m.ClientId AS Value FROM DemoClientMobiles m JOIN DemoClients c ON c.Id=m.ClientId AND c.BusinessId=m.BusinessId WHERE m.BusinessId={id} AND m.Mobile={WorkspaceIdentity.Mobile(user)} AND ({WorkspaceIdentity.IsLegacy(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=m.ClientId))").AnyAsync(ct)) return Results.NotFound();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoCustomerBusinessSettings(CustomerId,BusinessId,Enabled) VALUES ({Owner(user)},{id},{enabled}) ON CONFLICT(CustomerId,BusinessId) DO UPDATE SET Enabled=excluded.Enabled",ct);
            return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapPost("/customer/businesses/{id:int}/weekdays", async Task<IResult> (int id, CustomerWeekdaysInput input, ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => {
            if (string.IsNullOrEmpty(WorkspaceIdentity.Mobile(user))) return Results.Forbid();
            if (input.Weekdays is not int mask || mask is < 0 or > 127) return Results.BadRequest();
            if (!await db.Database.SqlQuery<int>($"SELECT m.ClientId AS Value FROM DemoClientMobiles m JOIN DemoClients c ON c.Id=m.ClientId AND c.BusinessId=m.BusinessId WHERE m.BusinessId={id} AND m.Mobile={WorkspaceIdentity.Mobile(user)} AND ({WorkspaceIdentity.IsLegacy(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=m.ClientId))").AnyAsync(ct)) return Results.NotFound();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoCustomerWeekdays(CustomerId,BusinessId,Weekdays) VALUES ({Owner(user)},{id},{mask}) ON CONFLICT(CustomerId,BusinessId) DO UPDATE SET Weekdays=excluded.Weekdays",ct);
            return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapPost("/customer/visits/{id:int}/due-date", async Task<IResult> (int id, CustomerDueInput input, ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => {
            if (string.IsNullOrEmpty(WorkspaceIdentity.Mobile(user))) return Results.Forbid();
            var visited = await db.Database.SqlQuery<string>($"SELECT v.Date AS Value FROM DemoClientVisits v JOIN DemoClientMobiles m ON m.ClientId=v.ClientId AND m.BusinessId=v.BusinessId WHERE v.Id={id} AND m.Mobile={WorkspaceIdentity.Mobile(user)} AND ({WorkspaceIdentity.IsLegacy(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=m.ClientId))").SingleOrDefaultAsync(ct);
            if (visited is null) return Results.NotFound();
            if (input.OverrideDate is DateOnly date && (date < DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3.5)) || date <= DateOnly.ParseExact(visited,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture) || date.Year>2100)) return Results.BadRequest();
            var value = input.OverrideDate?.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoCustomerDueOverrides(CustomerId,VisitId,OverrideDate) VALUES ({Owner(user)},{id},{value}) ON CONFLICT(CustomerId,VisitId) DO UPDATE SET OverrideDate=excluded.OverrideDate",ct);
            return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapGet("/categories", async (WorkspaceDb db, CancellationToken ct) => await db.Database.SqlQueryRaw<CategoryRow>("SELECT Id, Name FROM DemoCategories ORDER BY Name").ToListAsync(ct)).RequireAuthorization();
        api.MapPost("/categories", async Task<IResult> (NameInput input, WorkspaceDb db, CancellationToken ct) => {
            if (!Valid(input.Name)) return Results.BadRequest();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoCategories(Name) VALUES ({input.Name!.Trim()}) ON CONFLICT(Name) DO NOTHING", ct);
            return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole("admin"));
        api.MapGet("/fields", async (WorkspaceDb db, CancellationToken ct) => {
            var rows = await db.Database.SqlQueryRaw<FieldRow>("SELECT Id,CategoryId,Label,Type,Required,OptionsJson FROM DemoFieldDefinitions ORDER BY Id").ToListAsync(ct);
            return rows.Select(ToDefinition).ToArray();
        }).RequireAuthorization(p => p.RequireRole("admin", "provider"));
        api.MapPost("/fields", async Task<IResult> (FieldInput input, WorkspaceDb db, CancellationToken ct) => {
            if (!Valid(input.Label) || input.Type is not ("text" or "number" or "select")) return Results.BadRequest();
            var options = input.Options ?? [];
            if (options.Length > 30 || options.Any(o => !Valid(o)) || options.Distinct().Count() != options.Length || (input.Type == "select" ? options.Length < 2 : options.Length != 0)) return Results.BadRequest();
            if (!await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoCategories WHERE Id={input.CategoryId}").AnyAsync(ct)) return Results.BadRequest();
            var json = JsonSerializer.Serialize(options);
            var changed = await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoFieldDefinitions(CategoryId,Label,Type,Required,OptionsJson) VALUES ({input.CategoryId},{input.Label!.Trim()},{input.Type},{input.Required},{json}) ON CONFLICT(CategoryId,Label) DO NOTHING",ct);
            return changed == 0 ? Results.Conflict() : Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole("admin"));
        api.MapGet("/businesses", async (ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => await db.Database.SqlQuery<BusinessRow>($"SELECT Id, Name FROM DemoBusinesses WHERE Owner = {Owner(user)} ORDER BY Id").ToListAsync(ct)).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapPost("/businesses", async Task<IResult> (NameInput input, ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => {
            if (!Valid(input.Name)) return Results.BadRequest();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBusinesses(Owner,Name) VALUES ({Owner(user)},{input.Name!.Trim()})", ct);
            return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapGet("/businesses/{id:int}/profile", async Task<IResult> (int id, ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            var rows = await db.Database.SqlQuery<ProfileRow>($"SELECT FirstName, LastName, Province, City, Address, Latitude, Longitude, CategoryId,EXISTS(SELECT 1 FROM LocalBusinessPhotos img WHERE img.BusinessId={id}) AS HasPhoto FROM DemoBusinessProfiles WHERE BusinessId={id}").ToListAsync(ct);
            return Results.Ok(rows.SingleOrDefault());
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapPost("/businesses/profile", async Task<IResult> (ProfileInput input, ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => {
            if (!Valid(input.Name) || !Valid(input.FirstName) || !Valid(input.LastName) || !Valid(input.Province) || !Valid(input.City) || string.IsNullOrWhiteSpace(input.Address) || input.Address.Length > 500) return Results.BadRequest();
            if (input.Latitude.HasValue != input.Longitude.HasValue || input.Latitude is < -90 or > 90 || input.Longitude is < -180 or > 180) return Results.BadRequest();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            int id;
            if (input.Id is int existing) {
                if (!await Owns(db,existing,user,ct)) return Results.NotFound();
                id = existing;
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoBusinesses SET Name={input.Name!.Trim()} WHERE Id={id}",ct);
            } else {
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBusinesses(Owner,Name) VALUES ({Owner(user)},{input.Name!.Trim()})",ct);
                id = await db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync(ct);
            }
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBusinessProfiles(BusinessId,FirstName,LastName,Province,City,Address,Latitude,Longitude) VALUES ({id},{input.FirstName!.Trim()},{input.LastName!.Trim()},{input.Province!.Trim()},{input.City!.Trim()},{input.Address.Trim()},{input.Latitude},{input.Longitude}) ON CONFLICT(BusinessId) DO UPDATE SET FirstName=excluded.FirstName,LastName=excluded.LastName,Province=excluded.Province,City=excluded.City,Address=excluded.Address,Latitude=excluded.Latitude,Longitude=excluded.Longitude",ct);
            await tx.CommitAsync(ct);
            return Results.Ok(new { id });
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapPost("/businesses/{id:int}/category", async Task<IResult> (int id, CategoryInput input, ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => {
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            if (!await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoCategories WHERE Id={input.CategoryId}").AnyAsync(ct)) return Results.BadRequest();
            if(!await db.Database.SqlQuery<int>($"SELECT BusinessId AS Value FROM DemoBusinessProfiles WHERE BusinessId={id}").AnyAsync(ct))
                return Results.Conflict(new{reason="profile_required"});
            // Existing inactive services and their visits/bookings stay in their original category.
            // A provider must explicitly deactivate incompatible active offers first.
            if(await db.Database.SqlQuery<int>($"SELECT s.Id AS Value FROM DemoServices s WHERE s.BusinessId={id} AND s.CategoryId!={input.CategoryId} AND NOT EXISTS(SELECT 1 FROM LocalInactiveServices i WHERE i.ServiceId=s.Id)").AnyAsync(ct))
                return Results.Conflict(new{reason="active_services"});
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoBusinessProfiles SET CategoryId={input.CategoryId} WHERE BusinessId={id}",ct);
            await tx.CommitAsync(ct);return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapGet("/businesses/{id:int}/clients", async Task<IResult> (int id, ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            return Results.Ok(await db.Database.SqlQuery<ClientRow>($"SELECT c.Id,c.Name FROM DemoClients c WHERE c.BusinessId={id} AND ({WorkspaceConsent.IsLegacyProvider(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=c.Id)) ORDER BY c.Id").ToListAsync(ct));
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapPost("/businesses/{id:int}/clients", async Task<IResult> (int id, NameInput input, ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            if(!WorkspaceConsent.IsLegacyProvider(user)) return Results.Conflict();
            if (!Valid(input.Name)) return Results.BadRequest();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClients(BusinessId,Name) VALUES ({id},{input.Name!.Trim()})",ct);
            return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapGet("/businesses/{id:int}/customer-records", async Task<IResult> (int id, ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            return Results.Ok(await db.Database.SqlQuery<CustomerRecord>($"SELECT c.Id,c.Name,COALESCE(m.Mobile,'') AS Mobile FROM DemoClients c LEFT JOIN DemoClientMobiles m ON m.ClientId=c.Id WHERE c.BusinessId={id} AND ({WorkspaceConsent.IsLegacyProvider(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=c.Id)) ORDER BY c.Id").ToListAsync(ct));
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapPost("/businesses/{id:int}/customer-records", async Task<IResult> (int id, CustomerInput input, ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            if(!WorkspaceConsent.IsLegacyProvider(user)) return Results.Conflict();
            if (!Valid(input.Name) || input.Mobile is null || !System.Text.RegularExpressions.Regex.IsMatch(input.Mobile,@"\A09(?![46])[0-9]{9}\z")) return Results.BadRequest();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            if (await db.Database.SqlQuery<int>($"SELECT ClientId AS Value FROM DemoClientMobiles WHERE BusinessId={id} AND Mobile={input.Mobile}").AnyAsync(ct)) return Results.Conflict();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClients(BusinessId,Name) VALUES ({id},{input.Name!.Trim()})",ct);
            var clientId=await db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClientMobiles(ClientId,BusinessId,Mobile) VALUES ({clientId},{id},{input.Mobile})",ct);
            await tx.CommitAsync(ct);
            return Results.Ok(new { id=clientId });
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapGet("/businesses/{id:int}/customer-visits", async Task<IResult> (int id, ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            var rows = await db.Database.SqlQuery<CustomerVisit>($"SELECT v.Id,v.ClientId,v.ServiceId,v.CategoryId,v.Service,v.Date,v.BaseDue,v.NextDate,v.Note,COALESCE(f.SnapshotJson,'[]') AS SnapshotJson,rr.RecurrenceCount,rr.RecurrenceUnit,rr.VisitedAtUtc,rr.BaseDueAtUtc,rr.ProviderDueAtUtc FROM DemoClientVisits v LEFT JOIN DemoVisitFields f ON f.VisitId=v.Id LEFT JOIN LocalVisitRecurrences rr ON rr.VisitId=v.Id WHERE v.BusinessId={id} AND ({WorkspaceConsent.IsLegacyProvider(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=v.ClientId)) ORDER BY v.Date DESC,v.Id DESC").ToListAsync(ct);
            return Results.Ok(rows.Select(v => new { v.Id,v.ClientId,v.ServiceId,v.CategoryId,v.Service,v.Date,v.BaseDue,v.NextDate,v.Note,v.RecurrenceCount,v.RecurrenceUnit,v.VisitedAtUtc,v.BaseDueAtUtc,v.ProviderDueAtUtc,CustomFields=ReadSnapshots(v.SnapshotJson) }));
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapPost("/businesses/{id:int}/customer-visits", async Task<IResult> (int id, VisitInput input, ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            if (input.Date.Year is < 2000 or > 2100 || input.Date > ServiceRecurrence.Today(DateTimeOffset.UtcNow) || input.NextDate <= input.Date || input.Note?.Length > 1000) return Results.BadRequest();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            if (!await db.Database.SqlQuery<int>($"SELECT c.Id AS Value FROM DemoClients c WHERE c.Id={input.ClientId} AND c.BusinessId={id} AND ({WorkspaceConsent.IsLegacyProvider(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=c.Id))").AnyAsync(ct)) return Results.NotFound();
            var service=await db.Database.SqlQuery<ServiceRow>($"SELECT Id,Name,CategoryId,IntervalDays FROM DemoServices WHERE Id={input.ServiceId} AND BusinessId={id}").SingleOrDefaultAsync(ct);
            if (service is null) return Results.NotFound();
            if(input.Id is null && await db.Database.SqlQuery<int>($"SELECT ServiceId AS Value FROM LocalInactiveServices WHERE ServiceId={input.ServiceId}").AnyAsync(ct))return Results.NotFound();
            if (input.Id is null && await db.Database.SqlQuery<int>($"SELECT BusinessId AS Value FROM DemoBusinessProfiles WHERE BusinessId={id} AND CategoryId IS NOT NULL AND CategoryId!={service.CategoryId}").AnyAsync(ct)) return Results.NotFound();
            var interval=service.IntervalDays;
            var unit=await ServiceUnit(db,service.Id,ct);
            var visitTime=input.VisitTime;
            var date=input.Date.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
            var note=input.Note??"";
            FieldDefinition[] definitions;
            FieldSnapshot[] previousSnapshots = [];
            if (input.Id is int existingId) {
                var existing = await db.Database.SqlQuery<HistoricVisit>($"SELECT v.Date,v.BaseDue,COALESCE(f.SnapshotJson,'[]') AS SnapshotJson,rr.RecurrenceCount,rr.RecurrenceUnit,rr.VisitedAtUtc FROM DemoClientVisits v LEFT JOIN DemoVisitFields f ON f.VisitId=v.Id LEFT JOIN LocalVisitRecurrences rr ON rr.VisitId=v.Id WHERE v.Id={existingId} AND v.BusinessId={id} AND v.ServiceId={service.Id} AND ({WorkspaceConsent.IsLegacyProvider(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=v.ClientId))").SingleOrDefaultAsync(ct);
                if (existing is null) return Results.NotFound();
                previousSnapshots = ReadSnapshots(existing.SnapshotJson);
                // Recurrence changes apply to new visits. Historic edits retain their original
                // interval from the saved dates instead of using today's service configuration.
                var oldDate=DateOnly.ParseExact(existing.Date,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
                var oldDue=DateOnly.ParseExact(existing.BaseDue,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
                interval=existing.RecurrenceCount??(oldDue.DayNumber-oldDate.DayNumber);
                unit=existing.RecurrenceUnit??ServiceRecurrence.Day;
                visitTime??=existing.VisitedAtUtc is { } stored?ServiceRecurrence.LocalTime(stored):null;
                definitions = previousSnapshots.Select(f => new FieldDefinition(f.Id,service.CategoryId,f.Label,f.Type,f.Required,f.Options)).ToArray();
            } else {
                var rows = await db.Database.SqlQuery<FieldRow>($"SELECT Id,CategoryId,Label,Type,Required,OptionsJson FROM DemoFieldDefinitions WHERE CategoryId={service.CategoryId} ORDER BY Id").ToListAsync(ct);
                var ownFields=await db.Database.SqlQuery<ServiceFieldRow>($"SELECT Id,ServiceId,Label,Type,OptionsJson,IsActive FROM LocalServiceVisitFields WHERE ServiceId={service.Id} AND IsActive=1 ORDER BY Id").ToListAsync(ct);
                // Admin category field IDs are positive; service-specific definition IDs are
                // projected negatively. Both are stored as immutable historical snapshots.
                definitions = rows.Select(ToDefinition).Concat(ownFields.Select(f=>new FieldDefinition(-f.Id,service.CategoryId,f.Label,f.Type,false,JsonSerializer.Deserialize<string[]>(f.OptionsJson)??[]))).ToArray();
            }
            var recurrence=ServiceRecurrence.Create(interval,unit);
            var occurrence=recurrence?.Calculate(input.Date,visitTime,input.NextDate,DateTimeOffset.UtcNow);
            if(recurrence is null||occurrence is null)return Results.BadRequest();
            var baseline=occurrence.BaseDue.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
            var next=occurrence.ProviderDue.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
            var values = input.Fields ?? previousSnapshots.Select(f => new FieldValue(f.Id,f.Value)).ToArray();
            if (values.Length > 100 || values.Any(v => v is null) || values.Select(v => v.Id).Distinct().Count() != values.Length || values.Any(v => !definitions.Any(d => d.Id == v.Id))) return Results.BadRequest();
            var snapshots = new List<FieldSnapshot>();
            foreach (var field in definitions) {
                var value = values.FirstOrDefault(v => v.Id == field.Id)?.Value?.Trim() ?? "";
                if (!ValidField(field,value)) return Results.BadRequest();
                snapshots.Add(new(field.Id,field.Label,field.Type,field.Required,field.Options,value));
            }
            int savedId;
            if (input.Id is int visitId) {
                var changed=await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoClientVisits SET ClientId={input.ClientId},Date={date},BaseDue={baseline},NextDate={next},Note={note} WHERE Id={visitId} AND BusinessId={id} AND ServiceId={service.Id}",ct);
                if (changed==0) return Results.NotFound();
                savedId=visitId;
            } else {
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClientVisits(BusinessId,ClientId,ServiceId,CategoryId,Service,Date,BaseDue,NextDate,Note) VALUES ({id},{input.ClientId},{service.Id},{service.CategoryId},{service.Name},{date},{baseline},{next},{note})",ct);
                savedId=await db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync(ct);
            }
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalVisitRecurrences(VisitId,RecurrenceCount,RecurrenceUnit,VisitedAtUtc,BaseDueAtUtc,ProviderDueAtUtc) VALUES({savedId},{recurrence.Count},{recurrence.Unit},{occurrence.VisitedAtUtc},{occurrence.BaseDueAtUtc},{occurrence.ProviderDueAtUtc}) ON CONFLICT(VisitId) DO UPDATE SET RecurrenceCount=excluded.RecurrenceCount,RecurrenceUnit=excluded.RecurrenceUnit,VisitedAtUtc=excluded.VisitedAtUtc,BaseDueAtUtc=excluded.BaseDueAtUtc,ProviderDueAtUtc=excluded.ProviderDueAtUtc",ct);
            var snapshotJson=JsonSerializer.Serialize(snapshots);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoVisitFields(VisitId,SnapshotJson) VALUES ({savedId},{snapshotJson}) ON CONFLICT(VisitId) DO UPDATE SET SnapshotJson=excluded.SnapshotJson",ct);
            await tx.CommitAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapGet("/businesses/{id:int}/services", async Task<IResult> (int id, ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            return Results.Ok(await db.Database.SqlQuery<TemporalServiceRow>($"SELECT s.Id,s.Name,s.CategoryId,s.IntervalDays,COALESCE((SELECT rr.RecurrenceUnit FROM LocalServiceRecurrences rr WHERE rr.ServiceId=s.Id),'day') AS RecurrenceUnit,(SELECT DurationMinutes FROM LocalServiceBookingDurations d WHERE d.ServiceId=s.Id) AS DurationMinutes FROM DemoServices s LEFT JOIN DemoBusinessProfiles p ON p.BusinessId=s.BusinessId WHERE s.BusinessId={id} AND (p.CategoryId IS NULL OR p.CategoryId=s.CategoryId) AND NOT EXISTS(SELECT 1 FROM LocalInactiveServices i WHERE i.ServiceId=s.Id) ORDER BY s.Id").ToListAsync(ct));
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapGet("/businesses/{id:int}/service-catalog",async Task<IResult> (int id,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(!await Owns(db,id,user,ct))return Results.NotFound();
            return Results.Ok(await db.Database.SqlQuery<ServiceManagementRow>($"SELECT s.Id,s.Name,s.CategoryId,s.IntervalDays,NOT EXISTS(SELECT 1 FROM LocalInactiveServices i WHERE i.ServiceId=s.Id) AS IsActive,COALESCE((SELECT rr.RecurrenceUnit FROM LocalServiceRecurrences rr WHERE rr.ServiceId=s.Id),'day') AS RecurrenceUnit,(SELECT DurationMinutes FROM LocalServiceBookingDurations d WHERE d.ServiceId=s.Id) AS DurationMinutes FROM DemoServices s WHERE s.BusinessId={id} ORDER BY s.Id").ToListAsync(ct));
        }).RequireAuthorization(p=>p.RequireRole("provider"));
        api.MapPost("/businesses/{id:int}/services/{serviceId:int}/active",async Task<IResult> (int id,int serviceId,ServiceActiveInput input,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(input.IsActive is not bool active)return Results.BadRequest();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            if(!await Owns(db,id,user,ct)||!await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoServices WHERE Id={serviceId} AND BusinessId={id}").AnyAsync(ct))return Results.NotFound();
            if(active && await db.Database.SqlQuery<int>($"SELECT s.Id AS Value FROM DemoServices s JOIN DemoBusinessProfiles p ON p.BusinessId=s.BusinessId WHERE s.Id={serviceId} AND s.BusinessId={id} AND p.CategoryId IS NOT NULL AND p.CategoryId<>s.CategoryId").AnyAsync(ct))
                return Results.Conflict(new{reason="service_category"});
            if(active)await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM LocalInactiveServices WHERE ServiceId={serviceId}",ct);
            else await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalInactiveServices(ServiceId) VALUES({serviceId}) ON CONFLICT(ServiceId) DO NOTHING",ct);
            await tx.CommitAsync(ct);return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("provider"));
        api.MapPost("/businesses/{id:int}/services", async Task<IResult> (int id, ServiceInput input, ClaimsPrincipal user, WorkspaceDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            if (!Valid(input.Name) || input.Name!.Any(char.IsControl) || input.DurationMinutes is int duration && duration!=0 && !BookingAvailability.ValidDuration(duration) || ServiceRecurrence.Create(input.IntervalDays,input.RecurrenceUnit) is not { } recurrence) return Results.BadRequest();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            if (!await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoCategories WHERE Id={input.CategoryId}").AnyAsync(ct)) return Results.BadRequest();
            if(await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoServices WHERE BusinessId={id} AND CategoryId={input.CategoryId} AND Name={input.Name!.Trim()}").AnyAsync(ct))return Results.Conflict();
            var inserted=await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoServices(BusinessId,CategoryId,Name,IntervalDays) SELECT {id},{input.CategoryId},{input.Name!.Trim()},{input.IntervalDays} WHERE NOT EXISTS (SELECT 1 FROM DemoBusinessProfiles p WHERE p.BusinessId={id} AND p.CategoryId IS NOT NULL AND p.CategoryId!={input.CategoryId})",ct);
            if(inserted!=1)return Results.NotFound();
            var serviceId=await db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync(ct);
            await SaveServiceUnit(db,serviceId,recurrence.Unit,ct);
            if(input.DurationMinutes is int minutes)await SaveDuration(db,serviceId,minutes,ct);
            await tx.CommitAsync(ct);return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapPost("/businesses/{id:int}/services/{serviceId:int}",async Task<IResult> (int id,int serviceId,ServiceEditInput input,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(!Valid(input.Name)||input.Name!.Any(char.IsControl)||input.IntervalDays is <1 or >3650||input.DurationMinutes is int duration&&duration!=0&&!BookingAvailability.ValidDuration(duration))return Results.BadRequest();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            if(!await Owns(db,id,user,ct))return Results.NotFound();
            var service=await db.Database.SqlQuery<ServiceRow>($"SELECT Id,Name,CategoryId,IntervalDays FROM DemoServices WHERE Id={serviceId} AND BusinessId={id}").SingleOrDefaultAsync(ct);
            if(service is null)return Results.NotFound();
            if(!await IsOffered(db,id,serviceId,ct))return Results.Conflict(new{reason="service_category"});
            var priorUnit=await ServiceUnit(db,serviceId,ct);
            if(input.RecurrenceUnit is null&&priorUnit!=ServiceRecurrence.Day&&service.IntervalDays!=input.IntervalDays||
               ServiceRecurrence.Create(input.IntervalDays,input.RecurrenceUnit??priorUnit) is not { } recurrence)return Results.BadRequest();
            var label=input.Name!.Trim();
            // The booking list still joins the service label live. Do not silently rename
            // any historical booking; recurrence can still change for future visits.
            if(label!=service.Name&&await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoBookings WHERE BusinessId={id} AND ServiceId={serviceId}").AnyAsync(ct))
                return Results.Conflict(new{reason="booking_history"});
            if(await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoServices WHERE BusinessId={id} AND CategoryId={service.CategoryId} AND Name={label} AND Id<>{serviceId}").AnyAsync(ct))
                return Results.Conflict(new{reason="duplicate_name"});
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoServices SET Name={label},IntervalDays={input.IntervalDays} WHERE Id={serviceId} AND BusinessId={id}",ct);
            await SaveServiceUnit(db,serviceId,recurrence.Unit,ct);
            if(input.DurationMinutes is int minutes)await SaveDuration(db,serviceId,minutes,ct);
            await tx.CommitAsync(ct);return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("provider"));
        api.MapGet("/businesses/{id:int}/service-visit-fields",async Task<IResult> (int id,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(!await Owns(db,id,user,ct))return Results.NotFound();
            var rows=await db.Database.SqlQuery<ActiveServiceFieldRow>($"SELECT f.Id,s.Id AS ServiceId,s.CategoryId,f.Label,f.Type,f.OptionsJson FROM LocalServiceVisitFields f JOIN DemoServices s ON s.Id=f.ServiceId LEFT JOIN DemoBusinessProfiles p ON p.BusinessId=s.BusinessId WHERE s.BusinessId={id} AND f.IsActive=1 AND (p.CategoryId IS NULL OR p.CategoryId=s.CategoryId) AND NOT EXISTS(SELECT 1 FROM LocalInactiveServices i WHERE i.ServiceId=s.Id) ORDER BY s.Id,f.Id").ToListAsync(ct);
            return Results.Ok(rows.Select(f=>new{id=-f.Id,f.ServiceId,f.CategoryId,f.Label,f.Type,required=false,options=JsonSerializer.Deserialize<string[]>(f.OptionsJson)??[]}));
        }).RequireAuthorization(p=>p.RequireRole("provider"));
        api.MapGet("/businesses/{id:int}/services/{serviceId:int}/fields",async Task<IResult> (int id,int serviceId,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(!await Owns(db,id,user,ct)||!await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoServices WHERE Id={serviceId} AND BusinessId={id}").AnyAsync(ct))return Results.NotFound();
            var rows=await db.Database.SqlQuery<ServiceFieldRow>($"SELECT Id,ServiceId,Label,Type,OptionsJson,IsActive FROM LocalServiceVisitFields WHERE ServiceId={serviceId} ORDER BY Id").ToListAsync(ct);
            return Results.Ok(rows.Select(f=>new{f.Id,f.ServiceId,f.Label,f.Type,f.IsActive,required=false,options=JsonSerializer.Deserialize<string[]>(f.OptionsJson)??[]}));
        }).RequireAuthorization(p=>p.RequireRole("provider"));
        api.MapPost("/businesses/{id:int}/services/{serviceId:int}/fields",async Task<IResult> (int id,int serviceId,ServiceFieldInput input,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(!Valid(input.Label)||input.Label!.Any(char.IsControl)||input.Type is not ("text" or "number" or "select"))return Results.BadRequest();
            var options=input.Options??[];
            if(options.Length>30||options.Any(o=>!Valid(o)||o.Any(char.IsControl)))return Results.BadRequest();
            options=options.Select(o=>o.Trim()).ToArray();
            if(options.Distinct().Count()!=options.Length||(input.Type=="select"?options.Length<2:options.Length!=0))return Results.BadRequest();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            if(!await Owns(db,id,user,ct))return Results.NotFound();
            var service=await db.Database.SqlQuery<ServiceRow>($"SELECT Id,Name,CategoryId,IntervalDays FROM DemoServices WHERE Id={serviceId} AND BusinessId={id}").SingleOrDefaultAsync(ct);
            if(service is null)return Results.NotFound();
            if(!await IsOffered(db,id,serviceId,ct))return Results.Conflict();
            var label=input.Label!.Trim();
            if(await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoFieldDefinitions WHERE CategoryId={service.CategoryId} AND Label={label}").AnyAsync(ct))return Results.Conflict();
            var total=await db.Database.SqlQuery<int>($"SELECT (SELECT COUNT(*) FROM DemoFieldDefinitions WHERE CategoryId={service.CategoryId})+(SELECT COUNT(*) FROM LocalServiceVisitFields WHERE ServiceId={serviceId}) AS Value").SingleAsync(ct);
            if(total>=100)return Results.Conflict();
            var json=JsonSerializer.Serialize(options);
            var inserted=await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalServiceVisitFields(ServiceId,Label,Type,OptionsJson) VALUES({serviceId},{label},{input.Type},{json}) ON CONFLICT(ServiceId,Label) DO NOTHING",ct);
            if(inserted==0)return Results.Conflict();
            await tx.CommitAsync(ct);return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("provider"));
        api.MapPost("/businesses/{id:int}/services/{serviceId:int}/fields/{fieldId:int}/active",async Task<IResult> (int id,int serviceId,int fieldId,ServiceActiveInput input,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(input.IsActive is not bool active)return Results.BadRequest();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            if(!await Owns(db,id,user,ct)||!await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoServices WHERE Id={serviceId} AND BusinessId={id}").AnyAsync(ct))return Results.NotFound();
            var field=await db.Database.SqlQuery<ServiceFieldRow>($"SELECT Id,ServiceId,Label,Type,OptionsJson,IsActive FROM LocalServiceVisitFields WHERE Id={fieldId} AND ServiceId={serviceId}").SingleOrDefaultAsync(ct);
            if(field is null)return Results.NotFound();
            if(active && (!await IsOffered(db,id,serviceId,ct) || await db.Database.SqlQuery<int>($"SELECT d.Id AS Value FROM DemoFieldDefinitions d JOIN DemoServices s ON s.CategoryId=d.CategoryId WHERE s.Id={serviceId} AND d.Label={field.Label}").AnyAsync(ct)))return Results.Conflict();
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE LocalServiceVisitFields SET IsActive={active} WHERE Id={fieldId} AND ServiceId={serviceId}",ct);
            await tx.CommitAsync(ct);return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("provider"));
    }
    internal static async Task<string> ServiceUnit(WorkspaceDb db,int serviceId,CancellationToken ct) =>
        await db.Database.SqlQuery<string>($"SELECT RecurrenceUnit AS Value FROM LocalServiceRecurrences WHERE ServiceId={serviceId}").SingleOrDefaultAsync(ct)??ServiceRecurrence.Day;
    internal static Task<int> SaveServiceUnit(WorkspaceDb db,int serviceId,string unit,CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalServiceRecurrences(ServiceId,RecurrenceUnit) VALUES({serviceId},{unit}) ON CONFLICT(ServiceId) DO UPDATE SET RecurrenceUnit=excluded.RecurrenceUnit",ct);
    private static Task<bool> Owns(WorkspaceDb db,int id,ClaimsPrincipal user,CancellationToken ct) => db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoBusinesses WHERE Id={id} AND Owner={Owner(user)}").AnyAsync(ct);
    private static Task<bool> IsOffered(WorkspaceDb db,int id,int serviceId,CancellationToken ct)=>db.Database.SqlQuery<int>($"SELECT s.Id AS Value FROM DemoServices s JOIN DemoBusinessProfiles p ON p.BusinessId=s.BusinessId AND p.CategoryId=s.CategoryId WHERE s.Id={serviceId} AND s.BusinessId={id} AND NOT EXISTS(SELECT 1 FROM LocalInactiveServices i WHERE i.ServiceId=s.Id)").AnyAsync(ct);
    private static FieldDefinition ToDefinition(FieldRow row) => new(row.Id,row.CategoryId,row.Label,row.Type,row.Required,JsonSerializer.Deserialize<string[]>(row.OptionsJson) ?? []);
    private static FieldSnapshot[] ReadSnapshots(string json) => JsonSerializer.Deserialize<FieldSnapshot[]>(json) ?? [];
    internal static bool ValidField(FieldDefinition field,string value) => value.Length == 0 ? !field.Required : value.Length <= 200 && (field.Type switch {
        "text" => true,
        "number" => Regex.IsMatch(value,@"\A[+-]?[0-9]+(?:\.[0-9]+)?\z") && double.TryParse(value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var number) && double.IsFinite(number),
        "select" => field.Options.Contains(value),
        _ => false
    });
    internal sealed record CustomerBusinessRow(int Id,string Name,int CategoryId,string CategoryName,string City,string Address,bool Enabled,int Weekdays,bool HasPhoto,double? Latitude,double? Longitude);
    internal sealed record CustomerHistoryRow(int Id,int BusinessId,int ServiceId,string Service,string Date,string BaseDue,string NextDate,string SnapshotJson,string? OverrideDate,int? RecurrenceCount,string? RecurrenceUnit,DateTimeOffset? VisitedAtUtc,DateTimeOffset? BaseDueAtUtc,DateTimeOffset? ProviderDueAtUtc);
    internal sealed record CustomerWeekdaysInput(int? Weekdays);
    internal sealed record CustomerDueInput(DateOnly? OverrideDate);
    internal sealed record CustomerEnabledInput(bool? Enabled);
    internal sealed record FieldRow(int Id,int CategoryId,string Label,string Type,bool Required,string OptionsJson);
    internal sealed record FieldDefinition(int Id,int CategoryId,string Label,string Type,bool Required,string[] Options);
    internal sealed record FieldInput(int CategoryId,string? Label,string? Type,bool Required,string[]? Options);
    internal sealed record FieldValue(int Id,string? Value);
    internal sealed record FieldSnapshot(int Id,string Label,string Type,bool Required,string[] Options,string Value);
    internal sealed record CustomerRecord(int Id,string Name,string Mobile);
    internal sealed record CustomerInput(string? Name,string? Mobile);
    internal sealed record VisitInput(int? Id,int ClientId,int ServiceId,DateOnly Date,DateOnly? NextDate,string? Note,FieldValue[]? Fields = null,TimeOnly? VisitTime=null);
    internal sealed record CustomerVisit(int Id,int ClientId,int ServiceId,int CategoryId,string Service,string Date,string BaseDue,string NextDate,string Note,string SnapshotJson,int? RecurrenceCount,string? RecurrenceUnit,DateTimeOffset? VisitedAtUtc,DateTimeOffset? BaseDueAtUtc,DateTimeOffset? ProviderDueAtUtc);
    internal sealed record ProfileInput(int? Id,string? Name,string? FirstName,string? LastName,string? Province,string? City,string? Address,double? Latitude,double? Longitude);
    internal sealed record ProfileRow(string FirstName,string LastName,string Province,string City,string Address,double? Latitude,double? Longitude,int? CategoryId,bool HasPhoto);
    internal sealed record CategoryInput(int CategoryId);
    internal sealed record NameInput(string? Name);
    internal sealed record ServiceInput(string? Name,int CategoryId,int IntervalDays,int? DurationMinutes=null,string? RecurrenceUnit=null);
    internal sealed record CategoryRow(int Id,string Name);
    internal sealed record BusinessRow(int Id,string Name);
    internal sealed record ClientRow(int Id,string Name);
    internal sealed record ServiceRow(int Id,string Name,int CategoryId,int IntervalDays);
    internal sealed record TemporalServiceRow(int Id,string Name,int CategoryId,int IntervalDays,string RecurrenceUnit,int? DurationMinutes);
    internal sealed record ServiceManagementRow(int Id,string Name,int CategoryId,int IntervalDays,bool IsActive,string RecurrenceUnit,int? DurationMinutes);
    private sealed record ServiceActiveInput(bool? IsActive);
    private sealed record HistoricVisit(string Date,string BaseDue,string SnapshotJson,int? RecurrenceCount,string? RecurrenceUnit,DateTimeOffset? VisitedAtUtc);
    private sealed record ServiceEditInput(string? Name,int IntervalDays,int? DurationMinutes=null,string? RecurrenceUnit=null);
    private sealed record ServiceFieldInput(string? Label,string? Type,string[]? Options);
    private sealed record ServiceFieldRow(int Id,int ServiceId,string Label,string Type,string OptionsJson,bool IsActive);
    private sealed record ActiveServiceFieldRow(int Id,int ServiceId,int CategoryId,string Label,string Type,string OptionsJson);
}
