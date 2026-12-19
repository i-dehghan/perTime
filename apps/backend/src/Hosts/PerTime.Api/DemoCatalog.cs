using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

// Isolated development catalog; existing demo visit tables remain untouched.
internal static class DemoCatalog
{
    public static async Task Initialize(DemoDb db)
    {
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoCategories (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE)");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoBusinesses (Id INTEGER PRIMARY KEY AUTOINCREMENT, Owner TEXT NOT NULL, Name TEXT NOT NULL)");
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
    internal sealed record NameInput(string? Name);
    internal sealed record ServiceInput(string? Name,int CategoryId,int IntervalDays);
    internal sealed record CategoryRow(int Id,string Name);
    internal sealed record BusinessRow(int Id,string Name);
    internal sealed record ClientRow(int Id,string Name);
    internal sealed record ServiceRow(int Id,string Name,int CategoryId,int IntervalDays);
}
