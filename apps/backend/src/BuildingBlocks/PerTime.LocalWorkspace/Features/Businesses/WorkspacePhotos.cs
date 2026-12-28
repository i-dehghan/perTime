using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PerTime.Api;

// Development-only workspace; images are stored as bounded normalized JPEGs in SQLite.
internal static class WorkspacePhotos
{
    private static readonly SemaphoreSlim DecoderSlots = new(2, 2);

    internal static Task Initialize(WorkspaceDb db) => db.Database.ExecuteSqlRawAsync(
        "CREATE TABLE IF NOT EXISTS LocalBusinessPhotos (BusinessId INTEGER PRIMARY KEY REFERENCES DemoBusinesses(Id), Jpeg BLOB NOT NULL CHECK(length(Jpeg) BETWEEN 1 AND 1048576))");

#if LOCAL_ACCEPTANCE
    internal static async Task SeedAsync(WorkspaceDb db, int id, string kind, CancellationToken ct = default)
    {
        if(kind is not ("barber" or "auto-maintenance")) throw new ArgumentOutOfRangeException(nameof(kind));
        if(await db.Database.SqlQuery<int>($"SELECT BusinessId AS Value FROM LocalBusinessPhotos WHERE BusinessId={id}").AnyAsync(ct)) return;
        await using var stream=typeof(WorkspacePhotos).Assembly.GetManifestResourceStream($"PerTime.LocalAcceptance.Photos.{kind}.jpg")
            ?? throw new InvalidOperationException("Missing local profile image resource.");
        using var buffer=new MemoryStream();
        await stream.CopyToAsync(buffer, ct);
        var jpeg=BusinessPhotoNormalizer.Normalize(buffer.ToArray(), "image/jpeg")
            ?? throw new InvalidOperationException("Invalid local profile image resource.");
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalBusinessPhotos(BusinessId,Jpeg) VALUES({id},{jpeg}) ON CONFLICT(BusinessId) DO NOTHING",ct);
    }
#endif

    internal static void Map(RouteGroupBuilder api)
    {
        var provider = api.MapGroup("/provider/businesses").RequireAuthorization(p=>p.RequireRole("provider"));
        provider.MapGet("/{id:int}/photo",(int id,HttpContext http,WorkspaceDb db,CancellationToken ct)=>Read(id,http,db,false,ct));
        provider.MapPost("/{id:int}/photo", Upload);
        provider.MapDelete("/{id:int}/photo", Remove);
        var customer = api.MapGroup("/customer/businesses").RequireAuthorization(p=>p.RequireRole("customer"));
        customer.MapGet("/{id:int}/photo",(int id,HttpContext http,WorkspaceDb db,CancellationToken ct)=>Read(id,http,db,true,ct));
    }

    private static async Task<IResult> Read(int id,HttpContext http,WorkspaceDb db,bool customer,CancellationToken ct)
    {
        var user=http.User;
        var mobile=WorkspaceIdentity.Mobile(user);
        var owner=WorkspaceIdentity.Owner(user);
        if(customer && string.IsNullOrEmpty(mobile)) return Results.Forbid();
        var bytes=customer
            ? await db.Database.SqlQuery<byte[]>($"""
                SELECT p.Jpeg AS Value FROM LocalBusinessPhotos p WHERE p.BusinessId={id}
                AND EXISTS (SELECT 1 FROM DemoClientMobiles m JOIN DemoClients c ON c.Id=m.ClientId AND c.BusinessId=m.BusinessId
                    WHERE m.BusinessId=p.BusinessId AND m.Mobile={mobile} AND ({WorkspaceIdentity.IsLegacy(user)} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=c.Id)))
                """).SingleOrDefaultAsync(ct)
            : await db.Database.SqlQuery<byte[]>($"SELECT p.Jpeg AS Value FROM LocalBusinessPhotos p JOIN DemoBusinesses b ON b.Id=p.BusinessId WHERE p.BusinessId={id} AND b.Owner={owner}").SingleOrDefaultAsync(ct);
        if(bytes is null) return Results.NotFound();
        http.Response.Headers.CacheControl="private, no-store";
        http.Response.Headers["X-Content-Type-Options"]="nosniff";
        http.Response.Headers["Cross-Origin-Resource-Policy"]="same-origin";
        return Results.File(bytes,"image/jpeg");
    }

    private static async Task<IResult> Remove(int id,HttpContext http,WorkspaceDb db,CancellationToken ct)
    {
        var owner=WorkspaceIdentity.Owner(http.User);
        var affected=await db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM LocalBusinessPhotos WHERE BusinessId={id}
            AND EXISTS(SELECT 1 FROM DemoBusinesses WHERE Id=LocalBusinessPhotos.BusinessId AND Owner={owner})
            """,ct);
        return affected>0||await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoBusinesses WHERE Id={id} AND Owner={owner}").AnyAsync(ct)
            ?Results.NoContent():Results.NotFound();
    }

    private static async Task<IResult> Upload(int id,HttpContext http,WorkspaceDb db,CancellationToken ct)
    {
        var owner=WorkspaceIdentity.Owner(http.User);
        if(!await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoBusinesses WHERE Id={id} AND Owner={owner}").AnyAsync(ct)) return Results.NotFound();
        var contentType=http.Request.ContentType;
        if(!BusinessPhotoNormalizer.Supports(contentType)) return Results.StatusCode(415);
        if(http.Request.ContentLength is >BusinessPhotoNormalizer.MaxInputBytes) return Results.StatusCode(413);
        if(!await DecoderSlots.WaitAsync(0,ct)) return Results.StatusCode(429);
        try
        {
            using var bounded=new MemoryStream();
            var buffer=new byte[32768];
            int read;
            while((read=await http.Request.Body.ReadAsync(buffer,ct))!=0)
            {
                if(bounded.Length+read>BusinessPhotoNormalizer.MaxInputBytes) return Results.StatusCode(413);
                bounded.Write(buffer,0,read);
            }
            var jpeg=BusinessPhotoNormalizer.Normalize(bounded.ToArray(),contentType!);
            if(jpeg is null) return Results.BadRequest();
            var affected=await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO LocalBusinessPhotos(BusinessId,Jpeg) SELECT Id,{jpeg} FROM DemoBusinesses WHERE Id={id} AND Owner={owner}
                ON CONFLICT(BusinessId) DO UPDATE SET Jpeg=excluded.Jpeg
                """, ct);
            return affected==1?Results.NoContent():Results.NotFound();
        }
        finally { DecoderSlots.Release(); }
    }
}
