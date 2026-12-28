using PerTime.Operations;
using System.Security.Claims;
using PerTime.Api;

public static class SupportEndpoints
{
    public static void MapSupportEndpoints(this WebApplication app)
    {
        foreach(var role in new[]{"customer","provider","admin"})
        {
            var group=app.MapGroup("/api/v1/operations/"+role+"/support").WithTags("Central support").RequireAuthorization(p=>p.RequireRole(role));
            group.MapGet("",async (HttpContext http,int? page,int? size,CancellationToken ct)=>{
                if(!Resolve(http,out var actor,out var service))return Results.StatusCode(503);
                if(!SupportUseCases.TryPage(page,size,out var skip,out var take))return Results.BadRequest();
                return Results.Ok(await service!.ListAsync(actor,role,skip,take,ct));
            });
            group.MapGet("/{id:guid}",async (Guid id,HttpContext http,int? page,int? size,CancellationToken ct)=>{
                if(!Resolve(http,out var actor,out var service))return Results.StatusCode(503);
                if(!SupportUseCases.TryPage(page,size,out var skip,out var take))return Results.BadRequest();
                var result=await service!.GetAsync(actor,role,id,skip,take,ct);return result is null?Results.NotFound():Results.Ok(result);
            });
            if(role!="admin")group.MapPost("",async (CreateInput input,HttpContext http,CancellationToken ct)=>{
                if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
                if(!Resolve(http,out var actor,out var service))return Results.StatusCode(503);
                return Result(await service!.CreateAsync(actor,role,input.BusinessId,input.RequestId,input.Subject,input.Body,ct));
            });
            group.MapPost("/{id:guid}/messages",async (Guid id,ReplyInput input,HttpContext http,CancellationToken ct)=>{
                if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
                if(!Resolve(http,out var actor,out var service))return Results.StatusCode(503);
                return Result(await service!.ReplyAsync(actor,role,id,input.RequestId,input.Body,ct));
            });
            group.MapPost("/{id:guid}/status",async (Guid id,StatusInput input,HttpContext http,CancellationToken ct)=>{
                if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
                if(!Resolve(http,out var actor,out var service))return Results.StatusCode(503);
                return Result(await service!.ChangeStatusAsync(actor,role,id,input.State,ct));
            });
        }
    }
    private static bool Resolve(HttpContext http,out Guid actor,out SupportUseCases? service)
    {
        service=http.RequestServices.GetService<SupportUseCases>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out actor)&&service is not null;
    }
    private static IResult Result(TicketResult r)=>r.Outcome switch
    {
        TicketOutcome.Saved=>Results.Ok(new{id=r.Id}),TicketOutcome.NotFound=>Results.NotFound(),TicketOutcome.Conflict=>Results.Conflict(),_=>Results.BadRequest()
    };
    private sealed record CreateInput(Guid? BusinessId,Guid RequestId,string Subject,string Body);
    private sealed record ReplyInput(Guid RequestId,string Body);
    private sealed record StatusInput(string State);
}
