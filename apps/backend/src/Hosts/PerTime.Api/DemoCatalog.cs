using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

// Isolated development catalog; existing demo visit tables remain untouched.
internal static class DemoCatalog
{
    public static async Task Initialize(DemoDb db)
    {
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoCategories (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE)");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoBusinesses (Id INTEGER PRIMARY KEY AUTOINCREMENT, Owner TEXT NOT NULL, Name TEXT NOT NULL)");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoBusinessProfiles (BusinessId INTEGER PRIMARY KEY REFERENCES DemoBusinesses(Id), FirstName TEXT NOT NULL, LastName TEXT NOT NULL, Province TEXT NOT NULL, City TEXT NOT NULL, Address TEXT NOT NULL, Latitude REAL NULL, Longitude REAL NULL, CategoryId INTEGER NULL REFERENCES DemoCategories(Id))");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoClients (Id INTEGER PRIMARY KEY AUTOINCREMENT, BusinessId INTEGER NOT NULL REFERENCES DemoBusinesses(Id), Name TEXT NOT NULL)");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoServices (Id INTEGER PRIMARY KEY AUTOINCREMENT, BusinessId INTEGER NOT NULL REFERENCES DemoBusinesses(Id), CategoryId INTEGER NOT NULL REFERENCES DemoCategories(Id), Name TEXT NOT NULL, IntervalDays INTEGER NOT NULL CHECK(IntervalDays BETWEEN 1 AND 3650))");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoClientMobiles (ClientId INTEGER PRIMARY KEY REFERENCES DemoClients(Id), BusinessId INTEGER NOT NULL REFERENCES DemoBusinesses(Id), Mobile TEXT NOT NULL, UNIQUE(BusinessId,Mobile))");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoClientVisits (Id INTEGER PRIMARY KEY AUTOINCREMENT, BusinessId INTEGER NOT NULL REFERENCES DemoBusinesses(Id), ClientId INTEGER NOT NULL REFERENCES DemoClients(Id), ServiceId INTEGER NOT NULL REFERENCES DemoServices(Id), CategoryId INTEGER NOT NULL, Service TEXT NOT NULL, Date TEXT NOT NULL, BaseDue TEXT NOT NULL, NextDate TEXT NOT NULL, Note TEXT NOT NULL)");
    }
    private static bool Valid(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 120;
    private static string Owner(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier)!;
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/categories", async (DemoDb db, CancellationToken ct) => await db.Database.SqlQueryRaw<CategoryRow>("SELECT Id, Name FROM DemoCategories ORDER BY Name").ToListAsync(ct)).RequireAuthorization();
        api.MapPost("/categories", async Task<IResult> (NameInput input, DemoDb db, CancellationToken ct) => {
            if (!Valid(input.Name)) return Results.BadRequest();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoCategories(Name) VALUES ({input.Name!.Trim()}) ON CONFLICT(Name) DO NOTHING", ct);
            return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole("admin"));
        api.MapGet("/businesses", async (ClaimsPrincipal user, DemoDb db, CancellationToken ct) => await db.Database.SqlQuery<BusinessRow>($"SELECT Id, Name FROM DemoBusinesses WHERE Owner = {Owner(user)} ORDER BY Id").ToListAsync(ct)).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapPost("/businesses", async Task<IResult> (NameInput input, ClaimsPrincipal user, DemoDb db, CancellationToken ct) => {
            if (!Valid(input.Name)) return Results.BadRequest();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBusinesses(Owner,Name) VALUES ({Owner(user)},{input.Name!.Trim()})", ct);
            return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapGet("/businesses/{id:int}/profile", async Task<IResult> (int id, ClaimsPrincipal user, DemoDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            var rows = await db.Database.SqlQuery<ProfileRow>($"SELECT FirstName, LastName, Province, City, Address, Latitude, Longitude, CategoryId FROM DemoBusinessProfiles WHERE BusinessId={id}").ToListAsync(ct);
            return Results.Ok(rows.SingleOrDefault());
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapPost("/businesses/profile", async Task<IResult> (ProfileInput input, ClaimsPrincipal user, DemoDb db, CancellationToken ct) => {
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
        api.MapPost("/businesses/{id:int}/category", async Task<IResult> (int id, CategoryInput input, ClaimsPrincipal user, DemoDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            if (!await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoCategories WHERE Id={input.CategoryId}").AnyAsync(ct)) return Results.BadRequest();
            var changed = await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoBusinessProfiles SET CategoryId={input.CategoryId} WHERE BusinessId={id}",ct);
            return changed == 0 ? Results.Conflict() : Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapGet("/businesses/{id:int}/clients", async Task<IResult> (int id, ClaimsPrincipal user, DemoDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            return Results.Ok(await db.Database.SqlQuery<ClientRow>($"SELECT Id, Name FROM DemoClients WHERE BusinessId={id} ORDER BY Id").ToListAsync(ct));
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapPost("/businesses/{id:int}/clients", async Task<IResult> (int id, NameInput input, ClaimsPrincipal user, DemoDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            if (!Valid(input.Name)) return Results.BadRequest();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClients(BusinessId,Name) VALUES ({id},{input.Name!.Trim()})",ct);
            return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapGet("/businesses/{id:int}/customer-records", async Task<IResult> (int id, ClaimsPrincipal user, DemoDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            return Results.Ok(await db.Database.SqlQuery<CustomerRecord>($"SELECT c.Id,c.Name,COALESCE(m.Mobile,'') AS Mobile FROM DemoClients c LEFT JOIN DemoClientMobiles m ON m.ClientId=c.Id WHERE c.BusinessId={id} ORDER BY c.Id").ToListAsync(ct));
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapPost("/businesses/{id:int}/customer-records", async Task<IResult> (int id, CustomerInput input, ClaimsPrincipal user, DemoDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            if (!Valid(input.Name) || input.Mobile is null || !System.Text.RegularExpressions.Regex.IsMatch(input.Mobile,@"\A09(?![46])[0-9]{9}\z")) return Results.BadRequest();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            if (await db.Database.SqlQuery<int>($"SELECT ClientId AS Value FROM DemoClientMobiles WHERE BusinessId={id} AND Mobile={input.Mobile}").AnyAsync(ct)) return Results.Conflict();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClients(BusinessId,Name) VALUES ({id},{input.Name!.Trim()})",ct);
            var clientId=await db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClientMobiles(ClientId,BusinessId,Mobile) VALUES ({clientId},{id},{input.Mobile})",ct);
            await tx.CommitAsync(ct);
            return Results.Ok(new { id=clientId });
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapGet("/businesses/{id:int}/customer-visits", async Task<IResult> (int id, ClaimsPrincipal user, DemoDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            return Results.Ok(await db.Database.SqlQuery<CustomerVisit>($"SELECT Id,ClientId,ServiceId,CategoryId,Service,Date,BaseDue,NextDate,Note FROM DemoClientVisits WHERE BusinessId={id} ORDER BY Date DESC,Id DESC").ToListAsync(ct));
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapPost("/businesses/{id:int}/customer-visits", async Task<IResult> (int id, VisitInput input, ClaimsPrincipal user, DemoDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            if (input.Date.Year is < 2000 or > 2090 || input.Date > DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3.5)) || input.NextDate <= input.Date || input.Note?.Length > 1000) return Results.BadRequest();
            if (!await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoClients WHERE Id={input.ClientId} AND BusinessId={id}").AnyAsync(ct)) return Results.NotFound();
            var service=await db.Database.SqlQuery<ServiceRow>($"SELECT Id,Name,CategoryId,IntervalDays FROM DemoServices WHERE Id={input.ServiceId} AND BusinessId={id}").SingleOrDefaultAsync(ct);
            if (service is null) return Results.NotFound();
            var baseline=input.Date.AddDays(service.IntervalDays).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
            var date=input.Date.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
            var next=input.NextDate?.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)??baseline;
            var note=input.Note??"";
            if (input.Id is int visitId) {
                var changed=await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoClientVisits SET ClientId={input.ClientId},Date={date},BaseDue={baseline},NextDate={next},Note={note} WHERE Id={visitId} AND BusinessId={id} AND ServiceId={service.Id}",ct);
                return changed==0?Results.NotFound():Results.NoContent();
            }
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClientVisits(BusinessId,ClientId,ServiceId,CategoryId,Service,Date,BaseDue,NextDate,Note) VALUES ({id},{input.ClientId},{service.Id},{service.CategoryId},{service.Name},{date},{baseline},{next},{note})",ct);
            return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapGet("/businesses/{id:int}/services", async Task<IResult> (int id, ClaimsPrincipal user, DemoDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            return Results.Ok(await db.Database.SqlQuery<ServiceRow>($"SELECT Id, Name, CategoryId, IntervalDays FROM DemoServices WHERE BusinessId={id} ORDER BY Id").ToListAsync(ct));
        }).RequireAuthorization(p => p.RequireRole("provider"));
        api.MapPost("/businesses/{id:int}/services", async Task<IResult> (int id, ServiceInput input, ClaimsPrincipal user, DemoDb db, CancellationToken ct) => {
            if (!await Owns(db,id,user,ct)) return Results.NotFound();
            if (!Valid(input.Name) || input.IntervalDays is < 1 or > 3650) return Results.BadRequest();
            if (!await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoCategories WHERE Id={input.CategoryId}").AnyAsync(ct)) return Results.BadRequest();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoServices(BusinessId,CategoryId,Name,IntervalDays) VALUES ({id},{input.CategoryId},{input.Name!.Trim()},{input.IntervalDays})",ct);
            return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole("provider"));
    }
    private static Task<bool> Owns(DemoDb db,int id,ClaimsPrincipal user,CancellationToken ct) => db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoBusinesses WHERE Id={id} AND Owner={Owner(user)}").AnyAsync(ct);
    internal sealed record CustomerRecord(int Id,string Name,string Mobile);
    internal sealed record CustomerInput(string? Name,string? Mobile);
    internal sealed record VisitInput(int? Id,int ClientId,int ServiceId,DateOnly Date,DateOnly? NextDate,string? Note);
    internal sealed record CustomerVisit(int Id,int ClientId,int ServiceId,int CategoryId,string Service,string Date,string BaseDue,string NextDate,string Note);
    internal sealed record ProfileInput(int? Id,string? Name,string? FirstName,string? LastName,string? Province,string? City,string? Address,double? Latitude,double? Longitude);
    internal sealed record ProfileRow(string FirstName,string LastName,string Province,string City,string Address,double? Latitude,double? Longitude,int? CategoryId);
    internal sealed record CategoryInput(int CategoryId);
    internal sealed record NameInput(string? Name);
    internal sealed record ServiceInput(string? Name,int CategoryId,int IntervalDays);
    internal sealed record CategoryRow(int Id,string Name);
    internal sealed record BusinessRow(int Id,string Name);
    internal sealed record ClientRow(int Id,string Name);
    internal sealed record ServiceRow(int Id,string Name,int CategoryId,int IntervalDays);
}
