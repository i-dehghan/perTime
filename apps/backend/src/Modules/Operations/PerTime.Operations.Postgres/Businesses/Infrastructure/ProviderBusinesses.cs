using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public enum BusinessOutcome { Saved, NotFound, Invalid, Conflict }
public sealed record BusinessResult(BusinessOutcome Outcome,Guid? Id=null,string? Reason=null);
public sealed record ProfileInput(Guid? Id,Guid? RequestId,string FirstName,string LastName,string Name,string Province,string City,string Address,double? Latitude,double? Longitude);
public sealed record BusinessProfile(Guid Id,string FirstName,string LastName,string Name,string Province,string City,string Address,double? Latitude,double? Longitude,Guid? CategoryId,bool HasPhoto);
public sealed record ProviderServiceView(Guid Id,Guid CategoryId,string Name,int IntervalDays,int? DurationMinutes=null,string RecurrenceUnit=ServiceRecurrence.Day);
public sealed record ProviderServiceManagementView(Guid Id,Guid CategoryId,string Name,int IntervalDays,bool IsActive,int? DurationMinutes=null,string RecurrenceUnit=ServiceRecurrence.Day);
public sealed record ProviderServiceFieldView(Guid Id,Guid ServiceId,Guid CategoryId,string Label,string Type,bool Required,string[] Options,bool IsActive,bool IsShadowed=false);
public sealed record ProviderServiceFieldInput(string? Label,string? Type,string[]? Options);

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
            .Select(s=>new ProviderServiceView(s.Id,s.CategoryId,s.Name,s.IntervalDays,s.DurationMinutes,s.RecurrenceUnit)).ToListAsync(ct);
    }
    public async Task<List<ProviderServiceManagementView>?> ServiceCatalogAsync(Guid owner,Guid business,CancellationToken ct)
    {
        if(!await tenant.OwnedBusinesses(owner).AnyAsync(b=>b.Id==business,ct))return null;
        return await db.BusinessServices.AsNoTracking().Where(s=>s.BusinessId==business).OrderBy(s=>s.Name).ThenBy(s=>s.Id)
            .Select(s=>new ProviderServiceManagementView(s.Id,s.CategoryId,s.Name,s.IntervalDays,s.IsActive,s.DurationMinutes,s.RecurrenceUnit)).ToListAsync(ct);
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
    public async Task<BusinessResult> AddServiceAsync(Guid owner,Guid business,Guid category,string name,int? intervalDays,CancellationToken ct,int? durationMinutes=null,string? recurrenceUnit=null)
    {
        if(!Valid(name,120)||intervalDays is <1 or >3650||durationMinutes is int duration&&duration!=0&&!BookingAvailability.ValidDuration(duration)||intervalDays is null&&recurrenceUnit is not (null or ServiceRecurrence.Day)||
           intervalDays is int count&&ServiceRecurrence.Create(count,recurrenceUnit) is null)return new(BusinessOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var row=await LockOwned(owner,business,ct);
        if(row is null||row.CategoryId!=category)return new(BusinessOutcome.NotFound);
        var categoryRow=await db.Categories.AsNoTracking().SingleOrDefaultAsync(c=>c.Id==category&&c.IsActive,ct);
        if(categoryRow is null)return new(BusinessOutcome.NotFound);
        var label=name.Trim();var existing=await db.BusinessServices.AsNoTracking().FirstOrDefaultAsync(s=>s.BusinessId==business&&s.CategoryId==category&&s.Name==label&&s.IsActive,ct);
        if(existing is not null)return (intervalDays is null||existing.IntervalDays==intervalDays)&&(durationMinutes is null||existing.DurationMinutes==(durationMinutes==0?null:durationMinutes))&&(recurrenceUnit is null||existing.RecurrenceUnit==recurrenceUnit)?new(BusinessOutcome.Saved,existing.Id):new(BusinessOutcome.Conflict);
        var effectiveInterval=intervalDays??categoryRow.DefaultIntervalDays;
        if(effectiveInterval is null||ServiceRecurrence.Create(effectiveInterval.Value,recurrenceUnit) is not { } recurrence)return new(BusinessOutcome.Invalid);
        var service=new BusinessService{Id=Guid.NewGuid(),BusinessId=business,CategoryId=category,Name=label,IntervalDays=recurrence.Count,RecurrenceUnit=recurrence.Unit,DurationMinutes=durationMinutes==0?null:durationMinutes};
        db.BusinessServices.Add(service);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(BusinessOutcome.Saved,service.Id);
    }

    private Task<bool> IsOffered(Business business,BusinessService service,CancellationToken ct)=>
        service.IsActive&&business.CategoryId==service.CategoryId
            ?db.Categories.AnyAsync(c=>c.Id==service.CategoryId&&c.IsActive,ct):Task.FromResult(false);

    public async Task<BusinessResult> EditServiceAsync(Guid owner,Guid business,Guid serviceId,string? name,int intervalDays,CancellationToken ct,int? durationMinutes=null,string? recurrenceUnit=null)
    {
        if(!Valid(name,120)||intervalDays is <1 or >3650||durationMinutes is int duration&&duration!=0&&!BookingAvailability.ValidDuration(duration))return new(BusinessOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var businessRow=await LockOwned(owner,business,ct);
        if(businessRow is null)return new(BusinessOutcome.NotFound);
        var row=await db.BusinessServices.SingleOrDefaultAsync(s=>s.Id==serviceId&&s.BusinessId==business,ct);
        if(row is null)return new(BusinessOutcome.NotFound);
        if(!await IsOffered(businessRow,row,ct))return new(BusinessOutcome.Conflict);
        // Legacy clients may still edit calendar-day rows; an explicit unit is required
        // when changing a non-day amount so it cannot silently become days.
        if(recurrenceUnit is null&&row.RecurrenceUnit!=ServiceRecurrence.Day&&row.IntervalDays!=intervalDays||
           ServiceRecurrence.Create(intervalDays,recurrenceUnit??row.RecurrenceUnit) is not { } recurrence)return new(BusinessOutcome.Invalid);
        var label=name!.Trim();
        if(label!=row.Name&&await db.Bookings.AnyAsync(b=>b.BusinessId==business&&b.BusinessServiceId==serviceId,ct))
            return new(BusinessOutcome.Conflict,Reason:"booking_history");
        if(await db.BusinessServices.AnyAsync(s=>s.Id!=serviceId&&s.BusinessId==business&&s.CategoryId==row.CategoryId&&s.Name==label,ct))
            return new(BusinessOutcome.Conflict,Reason:"duplicate_name");
        row.Name=label;row.IntervalDays=recurrence.Count;row.RecurrenceUnit=recurrence.Unit;
        if(durationMinutes.HasValue)row.DurationMinutes=durationMinutes==0?null:durationMinutes;
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(BusinessOutcome.Saved,row.Id);
    }

    private static ProviderServiceFieldView FieldView(ServiceFieldDefinition field,Guid category,bool shadowed=false)=>
        new(field.Id,field.BusinessServiceId,category,field.Label,field.Type,false,JsonSerializer.Deserialize<string[]>(field.OptionsJson)??[],field.IsActive,shadowed);

    public async Task<List<ProviderServiceFieldView>?> ServiceFieldsAsync(Guid owner,Guid business,Guid serviceId,CancellationToken ct)
    {
        if(!await tenant.OwnedBusinesses(owner).AnyAsync(b=>b.Id==business,ct))return null;
        var service=await db.BusinessServices.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==serviceId&&s.BusinessId==business,ct);
        if(service is null)return null;
        var labels=await db.FieldDefinitions.AsNoTracking().Where(f=>f.CategoryId==service.CategoryId&&f.IsActive).Select(f=>f.Label).ToListAsync(ct);
        var rows=await db.ServiceFieldDefinitions.AsNoTracking().Where(f=>f.BusinessServiceId==serviceId).OrderBy(f=>f.Label).ThenBy(f=>f.Id).ToListAsync(ct);
        return rows.Select(f=>FieldView(f,service.CategoryId,labels.Contains(f.Label))).ToList();
    }

    public async Task<List<ProviderServiceFieldView>?> ActiveVisitFieldsAsync(Guid owner,Guid business,CancellationToken ct)
    {
        if(!await tenant.OwnedBusinesses(owner).AnyAsync(b=>b.Id==business,ct))return null;
        var rows=await (from field in db.ServiceFieldDefinitions.AsNoTracking()
            join service in db.BusinessServices.AsNoTracking() on field.BusinessServiceId equals service.Id
            join b in tenant.OwnedBusinesses(owner) on service.BusinessId equals b.Id
            where b.Id==business&&field.IsActive&&service.IsActive&&b.CategoryId==service.CategoryId&&
                db.Categories.Any(c=>c.Id==service.CategoryId&&c.IsActive)&&
                !db.FieldDefinitions.Any(f=>f.CategoryId==service.CategoryId&&f.IsActive&&f.Label==field.Label)
            orderby service.Id,field.Label,field.Id select new{Field=field,service.CategoryId}).ToListAsync(ct);
        return rows.Select(r=>FieldView(r.Field,r.CategoryId)).ToList();
    }

    public async Task<BusinessResult> AddFieldAsync(Guid owner,Guid business,Guid serviceId,ProviderServiceFieldInput input,CancellationToken ct)
    {
        if(!Valid(input.Label,120)||input.Type is not ("text" or "number" or "select"))return new(BusinessOutcome.Invalid);
        var options=input.Options??[];
        if(options.Length>30||options.Any(o=>!Valid(o,120)))return new(BusinessOutcome.Invalid);
        var normalized=options.Select(o=>o.Trim()).ToArray();
        if(normalized.Distinct(StringComparer.Ordinal).Count()!=normalized.Length||
            (input.Type=="select"?normalized.Length<2:normalized.Length!=0))return new(BusinessOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var b=await LockOwned(owner,business,ct);if(b is null)return new(BusinessOutcome.NotFound);
        var service=await db.BusinessServices.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==serviceId&&s.BusinessId==business,ct);
        if(service is null)return new(BusinessOutcome.NotFound);
        if(!await IsOffered(b,service,ct))return new(BusinessOutcome.Conflict);
        // Keep category definitions centrally authoritative. Existing snapshots are
        // separate; a later administrator field with the same label takes precedence for new visits.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(76845123)",ct);
        var label=input.Label!.Trim();
        if(await db.FieldDefinitions.AnyAsync(f=>f.CategoryId==service.CategoryId&&f.IsActive&&f.Label==label,ct)||
           await db.ServiceFieldDefinitions.AnyAsync(f=>f.BusinessServiceId==serviceId&&f.Label==label,ct))return new(BusinessOutcome.Conflict);
        var total=await db.FieldDefinitions.CountAsync(f=>f.CategoryId==service.CategoryId&&f.IsActive,ct)+
            await db.ServiceFieldDefinitions.CountAsync(f=>f.BusinessServiceId==serviceId,ct);
        if(total>=100)return new(BusinessOutcome.Conflict);
        var field=new ServiceFieldDefinition{Id=Guid.NewGuid(),BusinessServiceId=serviceId,Label=label,Type=input.Type,OptionsJson=JsonSerializer.Serialize(normalized)};
        db.ServiceFieldDefinitions.Add(field);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(BusinessOutcome.Saved,field.Id);
    }

    public async Task<BusinessResult> SetFieldActiveAsync(Guid owner,Guid business,Guid serviceId,Guid fieldId,bool active,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var b=await LockOwned(owner,business,ct);if(b is null)return new(BusinessOutcome.NotFound);
        var service=await db.BusinessServices.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==serviceId&&s.BusinessId==business,ct);
        if(service is null)return new(BusinessOutcome.NotFound);
        var field=await db.ServiceFieldDefinitions.SingleOrDefaultAsync(f=>f.Id==fieldId&&f.BusinessServiceId==serviceId,ct);
        if(field is null)return new(BusinessOutcome.NotFound);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(76845123)",ct);
        if(active&&(!await IsOffered(b,service,ct)||await db.FieldDefinitions.AnyAsync(f=>f.CategoryId==service.CategoryId&&f.IsActive&&f.Label==field.Label,ct)))
            return new(BusinessOutcome.Conflict);
        field.IsActive=active;await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(BusinessOutcome.Saved,field.Id);
    }

}
