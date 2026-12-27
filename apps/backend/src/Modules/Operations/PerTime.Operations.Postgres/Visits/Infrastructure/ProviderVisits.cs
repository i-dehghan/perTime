using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public enum VisitOutcome { Saved, NotFound, Invalid, Conflict }
public sealed record VisitResult(VisitOutcome Outcome,Guid? Id=null);
public sealed record VisitValue(Guid Id,string? Value);
public sealed record ProductionVisitInput(Guid? Id,Guid? RequestId,Guid ClientId,Guid ServiceId,DateOnly Date,DateOnly? NextDate,string? Note,VisitValue[]? Fields, TimeOnly? VisitTime=null);
public sealed record VisitSnapshot(Guid Id,string Label,string Type,bool Required,string[] Options,string Value);
public sealed record VisitDetails(Guid Id,Guid ClientId,Guid ServiceId,Guid CategoryId,string Service,DateOnly Date,DateOnly BaseDue,DateOnly NextDate,string Note,List<VisitSnapshot> CustomFields,string? RecurrenceUnit=null,int? RecurrenceCount=null,DateTimeOffset? VisitedAtUtc=null,DateTimeOffset? BaseDueAtUtc=null,DateTimeOffset? ProviderDueAtUtc=null);
public sealed record CustomerVisitDetail(Guid Id,string ServiceName,DateOnly VisitedOn,DateOnly BaseDue,DateOnly ProviderDue,List<CustomerVisitValue> CustomFields,string? RecurrenceUnit=null,int? RecurrenceCount=null,DateTimeOffset? VisitedAtUtc=null,DateTimeOffset? BaseDueAtUtc=null,DateTimeOffset? ProviderDueAtUtc=null);
public sealed record CustomerVisitValue(Guid Id,string Label,string Value);

public sealed class ProviderVisits(OperationsDbContext db,TenantScope tenant,TimeProvider clock)
{
    public async Task<List<VisitDetails>?> ProviderHistoryAsync(Guid owner,Guid business,int skip,int take,CancellationToken ct)
    {
        if(!await tenant.OwnedBusinesses(owner).AnyAsync(b=>b.Id==business,ct))return null;
        var rows=await (from v in tenant.ProviderVisits(owner,business)
            join s in tenant.ProviderServices(owner,business) on v.BusinessServiceId equals s.Id
            orderby v.VisitedOn descending,v.Id
            select new{Visit=v,s.CategoryId}).Skip(skip).Take(take).ToListAsync(ct);
        var ids=rows.Select(r=>r.Visit.Id).ToArray();
        var snapshots=await db.VisitFields.AsNoTracking().Where(f=>ids.Contains(f.VisitId)&&tenant.ProviderVisits(owner,business).Any(v=>v.Id==f.VisitId)).ToListAsync(ct);
        var serviceSnapshots=await db.ServiceVisitFields.AsNoTracking().Where(f=>ids.Contains(f.VisitId)&&tenant.ProviderVisits(owner,business).Any(v=>v.Id==f.VisitId)).ToListAsync(ct);
        return rows.Select(r=>new VisitDetails(r.Visit.Id,r.Visit.CustomerRelationshipId,r.Visit.BusinessServiceId,r.CategoryId,
            r.Visit.ServiceName,r.Visit.VisitedOn,r.Visit.BaseDue,r.Visit.ProviderDue,r.Visit.Note,
            snapshots.Where(f=>f.VisitId==r.Visit.Id).Select(ToSnapshot)
                .Concat(serviceSnapshots.Where(f=>f.VisitId==r.Visit.Id).Select(ToSnapshot)).ToList(),
                r.Visit.RecurrenceUnit,r.Visit.RecurrenceCount,r.Visit.VisitedAtUtc,r.Visit.BaseDueAtUtc,r.Visit.ProviderDueAtUtc)).ToList();
    }

    public async Task<List<CustomerVisitDetail>?> CustomerHistoryAsync(Guid customer,Guid business,int skip,int take,CancellationToken ct)
    {
        if(!await tenant.CustomerBusinesses(customer).AnyAsync(b=>b.Id==business,ct))return null;
        var rows=await tenant.CustomerVisits(customer,business).OrderByDescending(v=>v.VisitedOn).ThenBy(v=>v.Id).Skip(skip).Take(take).ToListAsync(ct);
        var ids=rows.Select(v=>v.Id).ToArray();
        var snapshots=await db.VisitFields.AsNoTracking().Where(f=>ids.Contains(f.VisitId)&&tenant.CustomerVisits(customer,business).Any(v=>v.Id==f.VisitId))
            .Select(f=>new{f.VisitId,f.DefinitionId,f.Label,f.Value}).ToListAsync(ct);
        var serviceSnapshots=await db.ServiceVisitFields.AsNoTracking().Where(f=>ids.Contains(f.VisitId)&&tenant.CustomerVisits(customer,business).Any(v=>v.Id==f.VisitId))
            .Select(f=>new{f.VisitId,f.DefinitionId,f.Label,f.Value}).ToListAsync(ct);
        return rows.Select(v=>new CustomerVisitDetail(v.Id,v.ServiceName,v.VisitedOn,v.BaseDue,v.ProviderDue,
            snapshots.Where(f=>f.VisitId==v.Id).Concat(serviceSnapshots.Where(f=>f.VisitId==v.Id))
                .Select(f=>new CustomerVisitValue(f.DefinitionId,f.Label,f.Value)).ToList(),
                v.RecurrenceUnit,v.RecurrenceCount,v.VisitedAtUtc,v.BaseDueAtUtc,v.ProviderDueAtUtc)).ToList();
    }

    private static VisitSnapshot ToSnapshot(VisitFieldValue f)=>new(f.DefinitionId,f.Label,f.Type,f.Required,JsonSerializer.Deserialize<string[]>(f.OptionsJson)??[],f.Value);
    private static VisitSnapshot ToSnapshot(ServiceVisitFieldValue f)=>new(f.DefinitionId,f.Label,f.Type,false,JsonSerializer.Deserialize<string[]>(f.OptionsJson)??[],f.Value);

    private static string Normalize(string value)=>new(value.Select(c=>c is >= '۰' and <= '۹'?(char)('0'+c-'۰'):c is >= '٠' and <= '٩'?(char)('0'+c-'٠'):c=='٫'?'.':c).ToArray());
    private static bool Valid(VisitSnapshot field,string input,out string value)
    {
        value=input.Trim();if(value.Length==0)return !field.Required;
        if(value.Length>200)return false;
        if(field.Type=="number")
        {
            value=Normalize(value);
            return decimal.TryParse(value,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out _);
        }
        return field.Type=="text"||field.Type=="select"&&field.Options.Contains(value,StringComparer.Ordinal);
    }

    public async Task<VisitResult> SaveAsync(Guid owner,Guid business,ProductionVisitInput input,CancellationToken ct)
    {
        var now=clock.GetUtcNow();var today=ServiceRecurrence.Today(now);
        if(input.Date.Year<2000||input.Date>today||input.NextDate is DateOnly next&&(next<=input.Date||next.Year>2100)||
           input.Note?.Length>1000||input.Id==null&&(input.RequestId is null||input.RequestId==Guid.Empty)||input.Fields?.Length>200||input.Fields?.Any(f=>f is null)==true)
            return new(VisitOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var owned=(await db.Businesses.FromSql($"SELECT * FROM pertime.businesses WHERE \"Id\"={business} AND \"OwnerAccountId\"={owner} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        if(owned is null||!await tenant.OwnedBusinesses(owner).AnyAsync(b=>b.Id==business,ct))return new(VisitOutcome.NotFound);
        var relation=(await db.CustomerRelationships.FromSql($"SELECT * FROM pertime.customer_relationships WHERE \"Id\"={input.ClientId} AND \"BusinessId\"={business} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        if(relation is null||!await tenant.ProviderCustomers(owner,business).AnyAsync(r=>r.Id==relation.Id,ct))return new(VisitOutcome.NotFound);
        var service=await db.BusinessServices.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==input.ServiceId&&s.BusinessId==business,ct);
        if(service is null)return new(VisitOutcome.NotFound);
        var replay=input.Id==null?await db.Visits.AsNoTracking().SingleOrDefaultAsync(v=>v.BusinessId==business&&v.CreationRequestId==input.RequestId,ct):null;
        if(replay is not null)
        {
            var previousCategory=await db.VisitFields.AsNoTracking().Where(f=>f.VisitId==replay.Id).ToListAsync(ct);
            var previousService=await db.ServiceVisitFields.AsNoTracking().Where(f=>f.VisitId==replay.Id).ToListAsync(ct);
            var previous=previousCategory.Select(ToSnapshot).Concat(previousService.Select(ToSnapshot)).ToArray();
            var incoming=input.Fields??[];
            if(incoming.Any(f=>f is null)||incoming.GroupBy(f=>f.Id).Any(g=>g.Count()!=1)||incoming.Any(f=>!previous.Any(p=>p.Id==f.Id)))return new(VisitOutcome.Conflict);
            bool same=replay.CustomerRelationshipId==relation.Id&&replay.BusinessServiceId==service.Id&&replay.VisitedOn==input.Date&&
                replay.ProviderDue==(input.NextDate??replay.BaseDue)&&
                (replay.VisitedAtUtc is { } storedTime?input.VisitTime==ServiceRecurrence.LocalTime(storedTime):input.VisitTime is null)&&replay.Note==(input.Note??"").Trim()&&
                previous.All(f=>Valid(f,incoming.SingleOrDefault(x=>x.Id==f.Id)?.Value??"",out var normalized)&&normalized==f.Value);
            return same?new(VisitOutcome.Saved,replay.Id):new(VisitOutcome.Conflict);
        }
        var existing=input.Id is Guid id?await db.Visits.SingleOrDefaultAsync(v=>v.Id==id&&v.BusinessId==business&&v.CustomerRelationshipId==relation.Id&&v.BusinessServiceId==service.Id,ct):null;
        if(input.Id!=null&&existing is null||existing is null&&!service.IsActive)return new(VisitOutcome.NotFound);
        var count=existing is null?service.IntervalDays:existing.RecurrenceCount??(existing.BaseDue.DayNumber-existing.VisitedOn.DayNumber);
        var unit=existing is null?service.RecurrenceUnit:existing.RecurrenceUnit??ServiceRecurrence.Day;
        var recurrence=ServiceRecurrence.Create(count,unit);
        var visitTime=input.VisitTime??(existing?.VisitedAtUtc is { } stored?ServiceRecurrence.LocalTime(stored):(TimeOnly?)null);
        var occurrence=recurrence?.Calculate(input.Date,visitTime,input.NextDate,now);
        if(recurrence is null||occurrence is null)return new(VisitOutcome.Invalid);
        var prior=existing is null?[]:await db.VisitFields.Where(f=>f.VisitId==existing.Id).ToListAsync(ct);
        var priorService=existing is null?[]:await db.ServiceVisitFields.Where(f=>f.VisitId==existing.Id).ToListAsync(ct);
        List<VisitFieldValue> fields;
        List<ServiceVisitFieldValue> serviceFields;
        if(existing is null)
        {
            // Central definitions and the selected offered service's optional fields
            // are captured separately. Central fields take precedence on label collisions.
            var definitions=await db.FieldDefinitions.AsNoTracking().Where(f=>f.CategoryId==service.CategoryId&&f.IsActive).ToListAsync(ct);
            fields=definitions.Select(f=>new VisitFieldValue{DefinitionId=f.Id,DefinitionVersion=f.Version,Label=f.Label,Type=f.Type,Required=f.Required,OptionsJson=f.OptionsJson}).ToList();
            var inheritedLabels=definitions.Select(f=>f.Label).ToHashSet(StringComparer.Ordinal);
            var own=owned.CategoryId==service.CategoryId
                ?await db.ServiceFieldDefinitions.AsNoTracking().Where(f=>f.BusinessServiceId==service.Id&&f.IsActive).ToListAsync(ct):[];
            serviceFields=own.Where(f=>!inheritedLabels.Contains(f.Label)).Select(f=>new ServiceVisitFieldValue{DefinitionId=f.Id,
                BusinessServiceId=service.Id,Label=f.Label,Type=f.Type,OptionsJson=f.OptionsJson}).ToList();
        }
        else {fields=prior;serviceFields=priorService;}
        var values=input.Fields??prior.Select(f=>new VisitValue(f.DefinitionId,f.Value))
            .Concat(priorService.Select(f=>new VisitValue(f.DefinitionId,f.Value))).ToArray();
        var snapshots=fields.Select(ToSnapshot).Concat(serviceFields.Select(ToSnapshot)).ToArray();
        if(values.GroupBy(f=>f.Id).Any(g=>g.Count()!=1)||values.Any(f=>!snapshots.Any(d=>d.Id==f.Id)))return new(VisitOutcome.Invalid);
        var normalizedValues=new Dictionary<Guid,string>();
        foreach(var field in snapshots)
        {
            if(!Valid(field,values.SingleOrDefault(x=>x.Id==field.Id)?.Value??"",out var value)||!normalizedValues.TryAdd(field.Id,value))
                return new(VisitOutcome.Invalid);
        }
        foreach(var field in fields)field.Value=normalizedValues[field.DefinitionId];
        foreach(var field in serviceFields)field.Value=normalizedValues[field.DefinitionId];
        var visit=existing??new ServiceVisit{Id=Guid.NewGuid(),CreationRequestId=input.RequestId,BusinessId=business,CustomerRelationshipId=relation.Id,BusinessServiceId=service.Id,ServiceName=service.Name,CreatedUtc=clock.GetUtcNow()};
        visit.VisitedOn=input.Date;visit.BaseDue=occurrence.BaseDue;visit.ProviderDue=occurrence.ProviderDue;visit.Note=(input.Note??"").Trim();
        visit.RecurrenceCount=recurrence.Count;visit.RecurrenceUnit=recurrence.Unit;
        visit.VisitedAtUtc=occurrence.VisitedAtUtc;visit.BaseDueAtUtc=occurrence.BaseDueAtUtc;visit.ProviderDueAtUtc=occurrence.ProviderDueAtUtc;
        if(existing is null)
        {
            db.Visits.Add(visit);foreach(var field in fields)field.VisitId=visit.Id;db.VisitFields.AddRange(fields);
            foreach(var field in serviceFields)field.VisitId=visit.Id;db.ServiceVisitFields.AddRange(serviceFields);
        }
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(VisitOutcome.Saved,visit.Id);
    }
}
