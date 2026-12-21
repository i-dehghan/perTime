using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public enum BusinessOutcome { Saved, NotFound, Invalid, Conflict }
public sealed record BusinessResult(BusinessOutcome Outcome,Guid? Id=null);
public sealed record ProfileInput(Guid? Id,Guid? RequestId,string FirstName,string LastName,string Name,string Province,string City,string Address,double? Latitude,double? Longitude);
public sealed record BusinessProfile(Guid Id,string FirstName,string LastName,string Name,string Province,string City,string Address,double? Latitude,double? Longitude,Guid? CategoryId,bool HasPhoto);
public sealed record ProviderServiceView(Guid Id,Guid CategoryId,string Name,int IntervalDays);
public sealed record ProviderServiceManagementView(Guid Id,Guid CategoryId,string Name,int IntervalDays,bool IsActive);

public sealed class ProviderBusinesses(OperationsDbContext db,TenantScope tenant,TimeProvider clock)
{
    private Task<bool> IsProvider(Guid account,CancellationToken ct)=>db.AccountRoles.AnyAsync(r=>r.AccountId==account&&r.Role=="provider",ct);
    private static bool Valid(string? value,int max)=>value?.Trim() is {Length:>0} text&&text.Length<=max&&!text.Any(char.IsControl);
    public Task<BusinessProfile?> ProfileAsync(Guid owner,Guid id,CancellationToken ct)=>tenant.OwnedBusinesses(owner).Where(b=>b.Id==id)
        .Select(b=>new BusinessProfile(b.Id,b.ContactFirstName,b.ContactLastName,b.Name,b.Province,b.City,b.Address,b.Latitude,b.Longitude,b.CategoryId,tenant.BusinessPhotoIds.Contains(b.Id))).SingleOrDefaultAsync(ct);

    public async Task<BusinessResult> SaveProfileAsync(Guid owner,ProfileInput input,CancellationToken ct)
    {
        if(!await IsProvider(owner,ct))return new(BusinessOutcome.NotFound);
        if(!Valid(input.FirstName,120)||!Valid(input.LastName,120)||!Valid(input.Name,120)||!Valid(input.Province,120)||!Valid(input.City,120)||!Valid(input.Address,500)||
           input.Latitude.HasValue!=input.Longitude.HasValue||input.Latitude is double lat&&(!double.IsFinite(lat)||lat is <-90 or >90)||
           input.Longitude is double lon&&(!double.IsFinite(lon)||lon is <-180 or >180)||input.Id==null&&(input.RequestId is null||input.RequestId==Guid.Empty))
            return new(BusinessOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        _=await db.Accounts.FromSql($"SELECT * FROM pertime.accounts WHERE \"Id\"={owner} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        Business? business;
        if(input.Id is Guid id)
        {
            business=(await db.Businesses.FromSql($"SELECT * FROM pertime.businesses WHERE \"Id\"={id} AND \"OwnerAccountId\"={owner} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
            if(business is null)return new(BusinessOutcome.NotFound);
        }
        else
        {
            var replay=await db.Businesses.AsNoTracking().SingleOrDefaultAsync(b=>b.OwnerAccountId==owner&&b.CreationRequestId==input.RequestId,ct);
            if(replay is not null)
                return replay.Name==input.Name.Trim()&&replay.ContactFirstName==input.FirstName.Trim()&&replay.ContactLastName==input.LastName.Trim()&&replay.City==input.City.Trim()&&replay.Province==input.Province.Trim()&&replay.Address==input.Address.Trim()&&replay.Latitude==input.Latitude&&replay.Longitude==input.Longitude
                    ?new(BusinessOutcome.Saved,replay.Id):new(BusinessOutcome.Conflict);
            business=new Business{Id=Guid.NewGuid(),OwnerAccountId=owner,CreationRequestId=input.RequestId,CreatedUtc=clock.GetUtcNow()};
            db.Businesses.Add(business);
        }
        business.ContactFirstName=input.FirstName.Trim();business.ContactLastName=input.LastName.Trim();business.Name=input.Name.Trim();
        business.Province=input.Province.Trim();business.City=input.City.Trim();business.Address=input.Address.Trim();business.Latitude=input.Latitude;business.Longitude=input.Longitude;
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(BusinessOutcome.Saved,business.Id);
    }

    private async Task<Business?> LockOwned(Guid owner,Guid business,CancellationToken ct)
    {
        if(!await IsProvider(owner,ct))return null;
        return (await db.Businesses.FromSql($"SELECT * FROM pertime.businesses WHERE \"Id\"={business} AND \"OwnerAccountId\"={owner} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
    }
    public async Task<BusinessOutcome> CategoryAsync(Guid owner,Guid business,Guid category,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var row=await LockOwned(owner,business,ct);
        if(row is null||!await db.Categories.AnyAsync(c=>c.Id==category&&c.IsActive,ct))return BusinessOutcome.NotFound;
        if(await db.BusinessServices.AnyAsync(s=>s.BusinessId==business&&s.CategoryId!=category&&s.IsActive,ct))return BusinessOutcome.Conflict;
        row.CategoryId=category;await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return BusinessOutcome.Saved;
    }
    public async Task<List<ProviderServiceView>?> ServicesAsync(Guid owner,Guid business,CancellationToken ct)
    {
        if(!await tenant.OwnedBusinesses(owner).AnyAsync(b=>b.Id==business,ct))return null;
        return await db.BusinessServices.AsNoTracking().Where(s=>s.BusinessId==business&&s.IsActive).OrderBy(s=>s.Name)
            .Select(s=>new ProviderServiceView(s.Id,s.CategoryId,s.Name,s.IntervalDays)).ToListAsync(ct);
    }
    public async Task<List<ProviderServiceManagementView>?> ServiceCatalogAsync(Guid owner,Guid business,CancellationToken ct)
    {
        if(!await tenant.OwnedBusinesses(owner).AnyAsync(b=>b.Id==business,ct))return null;
        return await db.BusinessServices.AsNoTracking().Where(s=>s.BusinessId==business).OrderBy(s=>s.Name).ThenBy(s=>s.Id)
            .Select(s=>new ProviderServiceManagementView(s.Id,s.CategoryId,s.Name,s.IntervalDays,s.IsActive)).ToListAsync(ct);
    }
    public async Task<BusinessResult> SetServiceActiveAsync(Guid owner,Guid business,Guid serviceId,bool active,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var businessRow=await LockOwned(owner,business,ct);
        if(businessRow is null)return new(BusinessOutcome.NotFound);
        var row=await db.BusinessServices.SingleOrDefaultAsync(s=>s.BusinessId==business&&s.Id==serviceId,ct);
        if(row is null)return new(BusinessOutcome.NotFound);
        if(active&&(row.CategoryId!=businessRow.CategoryId || !await db.Categories.AnyAsync(c=>c.Id==row.CategoryId&&c.IsActive,ct) ||
            await db.BusinessServices.AnyAsync(s=>s.Id!=serviceId&&s.BusinessId==business&&s.CategoryId==row.CategoryId&&s.Name==row.Name&&s.IsActive,ct)))
            return new(BusinessOutcome.Conflict);
        row.IsActive=active;await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(BusinessOutcome.Saved,row.Id);
    }
    public async Task<BusinessResult> AddServiceAsync(Guid owner,Guid business,Guid category,string name,int? intervalDays,CancellationToken ct)
    {
        if(!Valid(name,120)||intervalDays is <1 or >3650)return new(BusinessOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var row=await LockOwned(owner,business,ct);
        if(row is null||row.CategoryId!=category)return new(BusinessOutcome.NotFound);
        var categoryRow=await db.Categories.AsNoTracking().SingleOrDefaultAsync(c=>c.Id==category&&c.IsActive,ct);
        if(categoryRow is null)return new(BusinessOutcome.NotFound);
        var label=name.Trim();var existing=await db.BusinessServices.AsNoTracking().FirstOrDefaultAsync(s=>s.BusinessId==business&&s.CategoryId==category&&s.Name==label&&s.IsActive,ct);
        if(existing is not null)return (intervalDays is null||existing.IntervalDays==intervalDays)?new(BusinessOutcome.Saved,existing.Id):new(BusinessOutcome.Conflict);
        var effectiveInterval=intervalDays??categoryRow.DefaultIntervalDays;
        if(effectiveInterval is null)return new(BusinessOutcome.Invalid);
        var service=new BusinessService{Id=Guid.NewGuid(),BusinessId=business,CategoryId=category,Name=label,IntervalDays=effectiveInterval.Value};
        db.BusinessServices.Add(service);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(BusinessOutcome.Saved,service.Id);
    }
}
