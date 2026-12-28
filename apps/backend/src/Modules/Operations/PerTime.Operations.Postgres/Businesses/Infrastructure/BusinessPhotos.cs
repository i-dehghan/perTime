using PerTime.Operations;
using Microsoft.EntityFrameworkCore;

namespace PerTime.Operations.Postgres;

/// <summary>Photo bytes remain outside business list projections; customer visibility
/// is re-evaluated in the same SQL statement on every read.</summary>
public sealed class BusinessPhotos(OperationsDbContext db,TenantScope scope,TimeProvider clock) : IBusinessPhotos
{
    public Task<bool> IsOwnerAsync(Guid actor,Guid business,CancellationToken ct)=>
        scope.OwnedBusinesses(actor).AnyAsync(b=>b.Id==business,ct);

    public Task<byte[]?> ReadAsync(Guid actor,Guid business,bool customer,CancellationToken ct)
    {
        var visible=customer?scope.CustomerBusinesses(actor):scope.OwnedBusinesses(actor);
        return db.BusinessPhotos.AsNoTracking().Where(p=>p.BusinessId==business&&visible.Any(b=>b.Id==p.BusinessId))
            .Select(p=>p.Jpeg).SingleOrDefaultAsync(ct);
    }

    /// <summary>Idempotent removal restricted to the current owner and provider role.</summary>
    public async Task<bool> RemoveAsync(Guid actor,Guid business,CancellationToken ct)
    {
        var owned=scope.OwnedBusinesses(actor);
        var count=await db.BusinessPhotos.Where(p=>p.BusinessId==business&&owned.Any(b=>b.Id==p.BusinessId)).ExecuteDeleteAsync(ct);
        return count>0||await IsOwnerAsync(actor,business,ct);
    }

    /// <summary>Accepts canonical bytes only from the server image normalizer.</summary>
    public async Task<bool> SaveAsync(Guid actor,Guid business,byte[] jpeg,CancellationToken ct)
    {
        if(jpeg.Length is <3 or >1048576||jpeg[0]!=255||jpeg[1]!=216||jpeg[2]!=255)
            throw new ArgumentException("Expected normalized JPEG.",nameof(jpeg));
        // Recheck the authorized owner at write time. PostgreSQL upsert serializes
        // concurrent replacements; it never creates a photo for a foreign business.
        var count=await db.Database.ExecuteSqlAsync($"""
            INSERT INTO pertime.business_photos ("BusinessId","Jpeg","UpdatedUtc")
            SELECT b."Id",{jpeg},{clock.GetUtcNow()} FROM pertime.businesses b
            WHERE b."Id"={business} AND b."OwnerAccountId"={actor}
              AND EXISTS(SELECT 1 FROM pertime.account_roles r WHERE r."AccountId"={actor} AND r."Role"='provider')
            ON CONFLICT ("BusinessId") DO UPDATE SET "Jpeg"=EXCLUDED."Jpeg","UpdatedUtc"=EXCLUDED."UpdatedUtc"
            """,ct);
        return count==1;
    }
}
