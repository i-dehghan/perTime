using PerTime.Operations;
using System.Security.Claims;
using PerTime.Api;

public static class ProviderBusinessEndpoints
{
    public static void MapProviderBusinessEndpoints(this WebApplication app)
    {
        var group=app.MapGroup("/api/v1/operations/provider/businesses").WithTags("Provider business").RequireAuthorization(p=>p.RequireRole("provider"));
        group.MapGet("/{id:guid}/profile",async(Guid id,HttpContext http,CancellationToken ct)=>{
            if(!Resolve(http,out var owner,out var service))return Results.StatusCode(503);
            var profile=await service!.ProfileAsync(owner,id,ct);return profile is null?Results.NotFound():Results.Ok(profile);
        });
        group.MapPost("/profile",async(ProfileInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out var owner)||http.RequestServices.GetService<BusinessProfileCommands>() is not {} commands)return Results.StatusCode(503);
            return Result(await commands.SaveAsync(owner,input,ct));
        });
        group.MapPost("/{id:guid}/category",async(Guid id,CategoryInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Resolve(http,out var owner,out var service))return Results.StatusCode(503);
            return Result(new(await service!.CategoryAsync(owner,id,input.CategoryId,ct)));
        });
        group.MapGet("/{id:guid}/services",async(Guid id,HttpContext http,CancellationToken ct)=>{
            if(!Resolve(http,out var owner,out var service))return Results.StatusCode(503);
            var value=await service!.ServicesAsync(owner,id,ct);return value is null?Results.NotFound():Results.Ok(value);
        });
        group.MapGet("/{id:guid}/service-catalog",async(Guid id,HttpContext http,CancellationToken ct)=>{
            if(!Resolve(http,out var owner,out var service))return Results.StatusCode(503);
            var value=await service!.ServiceCatalogAsync(owner,id,ct);return value is null?Results.NotFound():Results.Ok(value);
        });
        group.MapPost("/{id:guid}/services/{serviceId:guid}",async(Guid id,Guid serviceId,EditServiceInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Resolve(http,out var owner,out var service))return Results.StatusCode(503);
            return Result(await service!.EditServiceAsync(owner,id,serviceId,input.Name,input.IntervalDays,ct,input.DurationMinutes,input.RecurrenceUnit));
        });
        group.MapGet("/{id:guid}/service-visit-fields",async(Guid id,HttpContext http,CancellationToken ct)=>{
            if(!Resolve(http,out var owner,out var service))return Results.StatusCode(503);
            var value=await service!.ActiveVisitFieldsAsync(owner,id,ct);return value is null?Results.NotFound():Results.Ok(value);
        });
        group.MapGet("/{id:guid}/services/{serviceId:guid}/fields",async(Guid id,Guid serviceId,HttpContext http,CancellationToken ct)=>{
            if(!Resolve(http,out var owner,out var service))return Results.StatusCode(503);
            var value=await service!.ServiceFieldsAsync(owner,id,serviceId,ct);return value is null?Results.NotFound():Results.Ok(value);
        });
        group.MapPost("/{id:guid}/services/{serviceId:guid}/fields",async(Guid id,Guid serviceId,ProviderServiceFieldInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Resolve(http,out var owner,out var service))return Results.StatusCode(503);
            return Result(await service!.AddFieldAsync(owner,id,serviceId,input,ct));
        });
        group.MapPost("/{id:guid}/services/{serviceId:guid}/fields/{fieldId:guid}/active",async(Guid id,Guid serviceId,Guid fieldId,ActiveInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(input.IsActive is not bool active)return Results.BadRequest();
            if(!Resolve(http,out var owner,out var service))return Results.StatusCode(503);
            return Result(await service!.SetFieldActiveAsync(owner,id,serviceId,fieldId,active,ct));
        });
        group.MapPost("/{id:guid}/services/{serviceId:guid}/active",async(Guid id,Guid serviceId,ActiveInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(input.IsActive is not bool active)return Results.BadRequest();
            if(!Resolve(http,out var owner,out var service))return Results.StatusCode(503);
            return Result(await service!.SetServiceActiveAsync(owner,id,serviceId,active,ct));
        });
        group.MapPost("/{id:guid}/services",async(Guid id,ServiceInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Resolve(http,out var owner,out var service))return Results.StatusCode(503);
            return Result(await service!.AddServiceAsync(owner,id,input.CategoryId,input.Name,input.IntervalDays,ct,input.DurationMinutes,input.RecurrenceUnit));
        });
    }
    private static bool Resolve(HttpContext http,out Guid owner,out IProviderBusinesses? service)
    {
        service=http.RequestServices.GetService<IProviderBusinesses>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out owner)&&service is not null;
    }
    private static IResult Result(BusinessResult result)=>result.Outcome switch
    {
        BusinessOutcome.Saved=>Results.Ok(new{id=result.Id}),BusinessOutcome.NotFound=>Results.NotFound(),BusinessOutcome.Conflict=>result.Reason is null?Results.Conflict():Results.Conflict(new{reason=result.Reason}),_=>Results.BadRequest()
    };
    private sealed record EditServiceInput(string? Name,int IntervalDays,int? DurationMinutes=null,string? RecurrenceUnit=null);
    private sealed record CategoryInput(Guid CategoryId);
    private sealed record ActiveInput(bool? IsActive);
    private sealed record ServiceInput(Guid CategoryId,string Name,int? IntervalDays,int? DurationMinutes=null,string? RecurrenceUnit=null);
}
