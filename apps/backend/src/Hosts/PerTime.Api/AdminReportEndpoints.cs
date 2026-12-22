using System.Security.Claims;
using PerTime.Operations.Postgres;
using PerTime.Identity;
using PerTime.Api;

public static class AdminReportEndpoints
{
    public static void MapAdminReportEndpoints(this WebApplication app)
    {
        var group=app.MapGroup("/api/v1/operations/admin").WithTags("Administration reports").RequireAuthorization(p=>p.RequireRole("admin"));
        group.MapGet("/businesses",async(int? page,int? size,HttpContext http,CancellationToken ct)=>{
            if(!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor)||http.RequestServices.GetService<AdminBusinesses>() is not { } businesses)
                return Results.StatusCode(503);
            var number=page??1;var limit=size??50;
            if(number is <1 or >10000||limit is <1 or >100)return Results.BadRequest();
            var value=await businesses.RowsAsync(actor,(number-1)*limit,limit,ct);
            return value is null?Results.NotFound():Results.Ok(value);
        });
        group.MapPost("/businesses",(AdminBusinessInput input,HttpContext http,CancellationToken ct)=>SaveBusiness(http,null,input,ct));
        group.MapPost("/businesses/{id:guid}",(Guid id,AdminBusinessInput input,HttpContext http,CancellationToken ct)=>SaveBusiness(http,id,input,ct));
        group.MapGet("/financial-report",async(int? days,int? page,int? size,HttpContext http,CancellationToken ct)=>{
            if(!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor)||http.RequestServices.GetService<AdminFinancialReports>() is not { } reports)
                return Results.StatusCode(503);
            var range=days??30;var number=page??1;var limit=size??25;
            if(range is not (7 or 30 or 90)||number is <1 or >10000||limit is <1 or >100)return Results.BadRequest();
            var value=await reports.ReadAsync(actor,range,number,limit,ct);
            return value is null?Results.NotFound():Results.Ok(value);
        });
        group.MapGet("/summary",async(HttpContext http,CancellationToken ct)=>{
            if(!Resolve(http,out var actor,out var reports))return Results.StatusCode(503);
            var value=await reports!.SummaryAsync(actor,ct);return value is null?Results.NotFound():Results.Ok(value);
        });
        group.MapGet("/records/{kind}",async(string kind,int? page,int? size,HttpContext http,CancellationToken ct)=>{
            if(!Resolve(http,out var actor,out var reports))return Results.StatusCode(503);
            var number=page??1;var limit=size??50;
            if(number is <1 or >10000||limit is <1 or >100)return Results.BadRequest();
            var value=await reports!.RowsAsync(actor,kind,(number-1)*limit,limit,ct);
            return value is null?Results.NotFound():Results.Ok(value);
        });
    }
    private static async Task<IResult> SaveBusiness(HttpContext http,Guid? id,AdminBusinessInput input,CancellationToken ct)
    {
        if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
        if(!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor)||http.RequestServices.GetService<AdminBusinesses>() is not { } businesses)
            return Results.StatusCode(503);
        if(id is null)
        {
            if(!IranianMobileNumber.TryParse(input.OwnerMobile,out var phone))return Results.BadRequest();
            input=input with {OwnerMobile=phone.CanonicalValue};
        }
        return (await businesses.SaveAsync(actor,id,input,ct)) switch
        {
            {Outcome:BusinessOutcome.Saved} result=>Results.Ok(new{id=result.Id}),
            {Outcome:BusinessOutcome.NotFound}=>Results.NotFound(),
            {Outcome:BusinessOutcome.Conflict}=>Results.Conflict(),
            _=>Results.BadRequest()
        };
    }

    private static bool Resolve(HttpContext http,out Guid actor,out AdminReports? reports)
    {
        reports=http.RequestServices.GetService<AdminReports>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out actor)&&reports is not null;
    }
}
