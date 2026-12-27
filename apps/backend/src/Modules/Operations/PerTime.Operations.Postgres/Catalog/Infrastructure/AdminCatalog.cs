using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public enum CatalogOutcome { Saved, NotFound, Invalid, Conflict }
public sealed record CatalogResult(CatalogOutcome Outcome,Guid? Id=null);
public sealed record CatalogCategory(Guid Id,string Name,Guid? ParentId,int? DefaultIntervalDays);
public sealed record CatalogField(Guid Id,Guid CategoryId,string Label,string Type,bool Required,string[] Options,int Version);
public sealed record FieldInput(Guid CategoryId,string Label,string Type,bool Required,string[] Options);

public sealed class AdminCatalog(OperationsDbContext db,TimeProvider clock)
{
    private Task<bool> IsAdmin(Guid actor,CancellationToken ct)=>db.AccountRoles.AnyAsync(r=>r.AccountId==actor&&r.Role=="admin",ct);
    public Task<List<CatalogCategory>> CategoriesAsync(CancellationToken ct)=>db.Categories.AsNoTracking().Where(c=>c.IsActive)
        .OrderBy(c=>c.Name).Select(c=>new CatalogCategory(c.Id,c.Name,c.ParentId,c.DefaultIntervalDays)).ToListAsync(ct);
    public async Task<List<CatalogField>> FieldsAsync(Guid? category,CancellationToken ct)
    {
        var rows=await db.FieldDefinitions.AsNoTracking().Where(f=>f.IsActive&&(!category.HasValue||f.CategoryId==category)&&db.Categories.Any(c=>c.Id==f.CategoryId&&c.IsActive))
            .OrderBy(f=>f.Label).ThenBy(f=>f.Id).ToListAsync(ct);
        return rows.Select(f=>new CatalogField(f.Id,f.CategoryId,f.Label,f.Type,f.Required,JsonSerializer.Deserialize<string[]>(f.OptionsJson)??[],f.Version)).ToList();
    }

    private static bool ValidName(string? value)=>value?.Trim() is {Length:>0 and <=120} text&&!text.Any(char.IsControl);
    public async Task<CatalogResult> SaveCategoryAsync(Guid admin,Guid? id,string? name,CancellationToken ct,Guid? parentId=null,int? defaultIntervalDays=null,bool updateDetails=false)
    {
        if(!await IsAdmin(admin,ct))return new(CatalogOutcome.NotFound);
        if(!ValidName(name)||defaultIntervalDays is <1 or >3650)return new(CatalogOutcome.Invalid);
        var label=name!.Trim();await using var tx=await db.Database.BeginTransactionAsync(ct);
        // Serialize catalog identity changes across hosts without overwriting existing categories.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(76845123)",ct);
        var category=id is null?new ServiceCategory{Id=Guid.NewGuid(),Name=label}:await db.Categories.SingleOrDefaultAsync(c=>c.Id==id&&c.IsActive,ct);
        if(category is null)return new(CatalogOutcome.NotFound);
        if(await db.Categories.AnyAsync(c=>c.Id!=category.Id&&c.Name==label,ct))return new(CatalogOutcome.Conflict);
        if(id is null||updateDetails)
        {
            // PRD hierarchy is a main category and its subcategories. A root with
            // existing children cannot be made a child; sibling/cycle races serialize.
            if(parentId is Guid parent)
            {
                if(parent==category.Id||!await db.Categories.AnyAsync(c=>c.Id==parent&&c.IsActive&&c.ParentId==null,ct)||
                   await db.Categories.AnyAsync(c=>c.ParentId==category.Id,ct))return new(CatalogOutcome.Invalid);
            }
            category.ParentId=parentId;category.DefaultIntervalDays=defaultIntervalDays;
        }
        category.Name=label;if(id is null)db.Categories.Add(category);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(CatalogOutcome.Saved,category.Id);
    }

    public async Task<CatalogResult> SaveFieldAsync(Guid admin,Guid? id,FieldInput input,CancellationToken ct)
    {
        if(!await IsAdmin(admin,ct))return new(CatalogOutcome.NotFound);
        if(!ValidName(input.Label)||input.Type is not ("text" or "number" or "select")||input.Options is null||input.Options.Length>50)return new(CatalogOutcome.Invalid);
        var options=input.Options.Select(x=>x?.Trim()).ToArray();
        if(input.Type=="select"&&(options.Length==0||options.Any(x=>x is not {Length:>0 and <=120}||x.Any(char.IsControl))||options.Distinct().Count()!=options.Length)
            ||input.Type!="select"&&options.Length!=0)return new(CatalogOutcome.Invalid);
        var label=input.Label.Trim();await using var tx=await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(76845123)",ct);
        if(!await db.Categories.AnyAsync(c=>c.Id==input.CategoryId&&c.IsActive,ct))return new(CatalogOutcome.NotFound);
        var previous=id is Guid fieldId?await db.FieldDefinitions.SingleOrDefaultAsync(f=>f.Id==fieldId&&f.IsActive,ct):null;
        if(id!=null&&previous is null)return new(CatalogOutcome.NotFound);
        if(previous!=null&&(previous.CategoryId!=input.CategoryId||previous.Type!=input.Type))return new(CatalogOutcome.Invalid);
        if(await db.FieldDefinitions.AnyAsync(f=>f.CategoryId==input.CategoryId&&f.Label==label&&f.IsActive&&f.Id!=id,ct))return new(CatalogOutcome.Conflict);
        var maxVersion=await db.FieldDefinitions.Where(f=>f.CategoryId==input.CategoryId&&f.Label==label).MaxAsync(f=>(int?)f.Version,ct)??0;
        var version=Math.Max(maxVersion,previous?.Version??0)+1;
        if(previous!=null){previous.IsActive=false;await db.SaveChangesAsync(ct);}
        var row=new FieldDefinition{Id=Guid.NewGuid(),CategoryId=input.CategoryId,Label=label,Type=input.Type,Required=input.Required,
            OptionsJson=JsonSerializer.Serialize(options),Version=version,IsActive=true};
        db.FieldDefinitions.Add(row);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(CatalogOutcome.Saved,row.Id);
    }

    public async Task<CatalogResult> UpdateServiceAsync(Guid admin,Guid id,string? name,int intervalDays,CancellationToken ct,string? recurrenceUnit=null)
    {
        if(!await IsAdmin(admin,ct))return new(CatalogOutcome.NotFound);
        if(!ValidName(name)||intervalDays is <1 or >3650)return new(CatalogOutcome.Invalid);
        var service=await db.BusinessServices.SingleOrDefaultAsync(s=>s.Id==id,ct);
        if(service is null)return new(CatalogOutcome.NotFound);
        if(recurrenceUnit is null&&service.RecurrenceUnit!=ServiceRecurrence.Day&&service.IntervalDays!=intervalDays||
           ServiceRecurrence.Create(intervalDays,recurrenceUnit??service.RecurrenceUnit) is not { } recurrence)return new(CatalogOutcome.Invalid);
        service.Name=name!.Trim();service.IntervalDays=recurrence.Count;service.RecurrenceUnit=recurrence.Unit;await db.SaveChangesAsync(ct);
        return new(CatalogOutcome.Saved,id);
    }

    public Task<int?> DefaultLeadDaysAsync(CancellationToken ct)=>db.PlatformSettings.AsNoTracking().Where(s=>s.Id==1).Select(s=>(int?)s.DefaultReminderLeadDays).SingleOrDefaultAsync(ct);
    public async Task<CatalogOutcome> SaveDefaultLeadDaysAsync(Guid admin,int days,CancellationToken ct)
    {
        if(!await IsAdmin(admin,ct))return CatalogOutcome.NotFound;
        if(days is <1 or >30)return CatalogOutcome.Invalid;
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO pertime.platform_settings ("Id","DefaultReminderLeadDays","UpdatedByAccountId","UpdatedUtc")
            VALUES (1,{days},{admin},{clock.GetUtcNow()})
            ON CONFLICT ("Id") DO UPDATE SET "DefaultReminderLeadDays"=EXCLUDED."DefaultReminderLeadDays",
                "UpdatedByAccountId"=EXCLUDED."UpdatedByAccountId","UpdatedUtc"=EXCLUDED."UpdatedUtc"
            """,ct);
        return CatalogOutcome.Saved;
    }
}
