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
