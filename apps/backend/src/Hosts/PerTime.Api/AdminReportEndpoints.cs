using System.Security.Claims;
using PerTime.Operations.Postgres;

public static class AdminReportEndpoints
{
    public static void MapAdminReportEndpoints(this WebApplication app)
    {
        var group=app.MapGroup("/api/v1/operations/admin").WithTags("Administration reports").RequireAuthorization(p=>p.RequireRole("admin"));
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
    private static bool Resolve(HttpContext http,out Guid actor,out AdminReports? reports)
    {
        reports=http.RequestServices.GetService<AdminReports>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out actor)&&reports is not null;
    }
}
