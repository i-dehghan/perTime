using PerTime.Operations;
using System.Security.Claims;
using PerTime.Api;

public static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this WebApplication app)
    {
        var group=app.MapGroup("/api/v1/operations/admin").WithTags("Administration catalog").RequireAuthorization(p=>p.RequireRole("admin"));
        group.MapGet("/categories",async(HttpContext http,CancellationToken ct)=>Resolve(http,out _,out var catalog)?Results.Ok(await catalog!.CategoriesAsync(ct)):Results.StatusCode(503));
        group.MapGet("/fields",async(HttpContext http,CancellationToken ct)=>Resolve(http,out _,out var catalog)?Results.Ok(await catalog!.FieldsAsync(null,ct)):Results.StatusCode(503));
        group.MapGet("/reminder-default",async(HttpContext http,CancellationToken ct)=>Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out _)&&http.RequestServices.GetService<PlatformReminderUseCases>() is {} settings?Results.Ok(new{days=await settings.DefaultLeadDaysAsync(ct)}):Results.StatusCode(503));
        group.MapPost("/categories", (NameInput input,HttpContext http,CancellationToken ct)=>Category(http,null,input,ct));
        group.MapPost("/categories/{id:guid}", (Guid id,NameInput input,HttpContext http,CancellationToken ct)=>Category(http,id,input,ct));
        group.MapPost("/fields", (FieldInput input,HttpContext http,CancellationToken ct)=>Field(http,null,input,ct));
        group.MapPost("/fields/{id:guid}", (Guid id,FieldInput input,HttpContext http,CancellationToken ct)=>Field(http,id,input,ct));
        group.MapPost("/services/{id:guid}",async(Guid id,ServiceInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!ResolveCommands(http,out var actor,out var catalog))return Results.StatusCode(503);
            return Result(await catalog!.UpdateServiceAsync(actor,id,input.Name,input.IntervalDays,ct,input.RecurrenceUnit));
        });
        group.MapPost("/reminder-default",async(DaysInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor)||http.RequestServices.GetService<PlatformReminderUseCases>() is not {} settings)return Results.StatusCode(503);
            return (await settings.SaveAsync(actor,input.Days,ct)) switch {SettingsOutcome.Saved=>Results.Ok(new{id=(Guid?)null}),SettingsOutcome.NotFound=>Results.NotFound(),_=>Results.BadRequest()};
        });
        // Provider catalog metadata is public only to authenticated providers, and contains no customer data.
        var provider=app.MapGroup("/api/v1/operations/provider").WithTags("Provider catalog").RequireAuthorization(p=>p.RequireRole("provider"));
        provider.MapGet("/categories",async(HttpContext http,CancellationToken ct)=>Resolve(http,out _,out var catalog)?Results.Ok(await catalog!.CategoriesAsync(ct)):Results.StatusCode(503));
        provider.MapGet("/categories/{id:guid}/fields",async(Guid id,HttpContext http,CancellationToken ct)=>Resolve(http,out _,out var catalog)?Results.Ok(await catalog!.FieldsAsync(id,ct)):Results.StatusCode(503));
    }
    private static async Task<IResult> Category(HttpContext http,Guid? id,NameInput input,CancellationToken ct)
    {
        if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
        if(!ResolveCommands(http,out var actor,out var catalog))return Results.StatusCode(503);
        return Result(await catalog!.SaveCategoryAsync(actor,id,input.Name,ct,input.ParentId,input.DefaultIntervalDays,input.UpdateDetails));
    }
    private static async Task<IResult> Field(HttpContext http,Guid? id,FieldInput input,CancellationToken ct)
    {
        if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
        if(!ResolveCommands(http,out var actor,out var catalog))return Results.StatusCode(503);
        return Result(await catalog!.SaveFieldAsync(actor,id,input,ct));
    }
    private static bool ResolveCommands(HttpContext http,out Guid actor,out CatalogCommands? commands)
    {
        commands=http.RequestServices.GetService<CatalogCommands>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out actor)&&commands is not null;
    }
    private static bool Resolve(HttpContext http,out Guid actor,out IAdminCatalog? catalog)
    {
        catalog=http.RequestServices.GetService<IAdminCatalog>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out actor)&&catalog is not null;
    }
    private static IResult Result(CatalogResult value)=>value.Outcome switch
    {
        CatalogOutcome.Saved=>Results.Ok(new{id=value.Id}),CatalogOutcome.Conflict=>Results.Conflict(),CatalogOutcome.NotFound=>Results.NotFound(),_=>Results.BadRequest()
    };
    private sealed record NameInput(string? Name,Guid? ParentId=null,int? DefaultIntervalDays=null,bool UpdateDetails=false);
    private sealed record ServiceInput(string? Name,int IntervalDays,string? RecurrenceUnit=null);
    private sealed record DaysInput(int Days);
}
