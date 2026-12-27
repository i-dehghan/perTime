using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed record AdminBusinessRecord(Guid Id,string Name,Guid? CategoryId,string CategoryName,string OwnerName,
    string OwnerHint,string Province,string City,string Address,string Status,int ActiveServices);
public sealed record AdminBusinessInput(string? Name,Guid CategoryId,string? OwnerMobile,string? Province,string? City,string? Address);

/// <summary>Central business management. It never grants roles, moves customer data
/// to another owner or changes historical service/visit records.</summary>
public sealed class AdminBusinesses(OperationsDbContext db,TimeProvider clock)
{
    private Task<bool> IsAdmin(Guid actor,CancellationToken ct)=>db.AccountRoles.AnyAsync(r=>r.AccountId==actor&&r.Role=="admin",ct);

    public async Task<List<AdminBusinessRecord>?> RowsAsync(Guid actor,int skip,int take,CancellationToken ct)
    {
        if(!await IsAdmin(actor,ct))return null;
        return await (from b in db.Businesses.AsNoTracking()
            join a in db.Accounts.AsNoTracking() on b.OwnerAccountId equals a.Id
            join c in db.Categories.AsNoTracking() on b.CategoryId equals (Guid?)c.Id into categories
            from c in categories.DefaultIfEmpty()
            orderby b.CreatedUtc descending,b.Id
            select new AdminBusinessRecord(b.Id,b.Name,b.CategoryId,c==null?"":c.Name,a.DisplayName,
                "••••"+a.Mobile.Substring(9),b.Province,b.City,b.Address,
                b.CategoryId==null?"incomplete":"registered",
                db.BusinessServices.Count(s=>s.BusinessId==b.Id&&s.IsActive))).Skip(skip).Take(take).ToListAsync(ct);
    }

    private static bool ValidOptional(string? value,int max)=>value is null||value.Length<=max&&!value.Any(char.IsControl);

    // Owner mobile is canonicalized at the API boundary, and only resolved to an
    // existing provider account. An edit does not accept an owner mobile at all.
    public async Task<BusinessResult> SaveAsync(Guid actor,Guid? id,AdminBusinessInput input,CancellationToken ct)
    {
        if(!await IsAdmin(actor,ct))return new(BusinessOutcome.NotFound);
        if(input.Name?.Trim() is not {Length:>0 and <=120} name||input.Name?.Any(char.IsControl)==true||input.CategoryId==Guid.Empty||
           !ValidOptional(input.Province,120)||!ValidOptional(input.City,120)||!ValidOptional(input.Address,500)||
           (id is null?string.IsNullOrWhiteSpace(input.OwnerMobile):!string.IsNullOrWhiteSpace(input.OwnerMobile)))
            return new(BusinessOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(!await db.Categories.AnyAsync(c=>c.Id==input.CategoryId&&c.IsActive,ct))return new(BusinessOutcome.Invalid);

        Guid? owner=id is Guid existing
            ?await db.Businesses.AsNoTracking().Where(b=>b.Id==existing).Select(b=>(Guid?)b.OwnerAccountId).SingleOrDefaultAsync(ct)
            :await db.Accounts.AsNoTracking().Where(a=>a.Mobile==input.OwnerMobile).Select(a=>(Guid?)a.Id).SingleOrDefaultAsync(ct);
        if(owner is not Guid ownerId)return new(BusinessOutcome.NotFound);
        // Same lock order as provider profile creation/edit: owner, then business.
        var account=(await db.Accounts.FromSql($"SELECT * FROM pertime.accounts WHERE \"Id\"={ownerId} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        if(account is null)return new(BusinessOutcome.NotFound);
        Business row;
        if(id is Guid businessId)
        {
            var current=(await db.Businesses.FromSql($"SELECT * FROM pertime.businesses WHERE \"Id\"={businessId} AND \"OwnerAccountId\"={ownerId} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
            if(current is null)return new(BusinessOutcome.NotFound);
            if(await db.BusinessServices.AnyAsync(s=>s.BusinessId==businessId&&s.IsActive&&s.CategoryId!=input.CategoryId,ct))
                return new(BusinessOutcome.Conflict);
            row=current;
        }
        else
        {
            if(!await db.AccountRoles.AnyAsync(r=>r.AccountId==ownerId&&r.Role=="provider",ct))return new(BusinessOutcome.NotFound);
            var names=account.DisplayName.Split(' ',2,StringSplitOptions.RemoveEmptyEntries);
            row=new Business{Id=Guid.NewGuid(),OwnerAccountId=ownerId,CreatedUtc=clock.GetUtcNow(),
                ContactFirstName=names.FirstOrDefault()??"",ContactLastName=names.Length>1?names[1]:""};
        }
        if(await db.Businesses.AnyAsync(b=>b.OwnerAccountId==ownerId&&b.Id!=row.Id&&b.Name==name,ct))return new(BusinessOutcome.Conflict);
        row.Name=name;row.CategoryId=input.CategoryId;row.Province=input.Province?.Trim()??"";
        row.City=input.City?.Trim()??"";row.Address=input.Address?.Trim()??"";
        if(id is null)db.Businesses.Add(row);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return new(BusinessOutcome.Saved,row.Id);
    }
}
