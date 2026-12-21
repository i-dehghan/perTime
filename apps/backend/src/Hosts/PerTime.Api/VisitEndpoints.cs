using System.Security.Claims;
using PerTime.Api;
using PerTime.Operations.Postgres;

public static class VisitEndpoints
{
    public static void MapVisitEndpoints(this WebApplication app)
    {
        var provider=app.MapGroup("/api/v1/operations/provider/businesses/{businessId:guid}").WithTags("Provider visits").RequireAuthorization(p=>p.RequireRole("provider"));
        var customer=app.MapGroup("/api/v1/operations/customer/businesses/{businessId:guid}").WithTags("Customer history").RequireAuthorization(p=>p.RequireRole("customer"));
        provider.MapGet("/customer-visits",async(Guid businessId,int? page,int? size,HttpContext http,CancellationToken ct)=>{
            if(!Resolve(http,out var actor,out var service))return Results.StatusCode(503);
            if(!Page(page,size,out var skip,out var take))return Results.BadRequest();
            var value=await service!.ProviderHistoryAsync(actor,businessId,skip,take,ct);return value is null?Results.NotFound():Results.Ok(value);
        });
        provider.MapPost("/customer-visits",async(Guid businessId,ProductionVisitInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Resolve(http,out var actor,out var service))return Results.StatusCode(503);
            var result=await service!.SaveAsync(actor,businessId,input,ct);
            return result.Outcome switch{VisitOutcome.Saved=>Results.Ok(new{id=result.Id}),VisitOutcome.NotFound=>Results.NotFound(),VisitOutcome.Conflict=>Results.Conflict(),_=>Results.BadRequest()};
        });
        customer.MapGet("/visit-history",async(Guid businessId,int? page,int? size,HttpContext http,CancellationToken ct)=>{
            if(!Resolve(http,out var actor,out var service))return Results.StatusCode(503);
            if(!Page(page,size,out var skip,out var take))return Results.BadRequest();
            var value=await service!.CustomerHistoryAsync(actor,businessId,skip,take,ct);return value is null?Results.NotFound():Results.Ok(value);
        });
    }
    private static bool Resolve(HttpContext http,out Guid actor,out ProviderVisits? service)
    {
        service=http.RequestServices.GetService<ProviderVisits>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out actor)&&service is not null;
    }
    private static bool Page(int? page,int? size,out int skip,out int take){var number=page??1;take=size??50;skip=0;if(number is <1 or >10000||take is <1 or >100)return false;skip=(number-1)*take;return true;}
}
