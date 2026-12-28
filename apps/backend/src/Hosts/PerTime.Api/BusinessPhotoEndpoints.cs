using PerTime.Operations;
using System.Security.Claims;
using PerTime.Api;

public static class BusinessPhotoEndpoints
{
    // Bounded concurrent CPU/memory consumption per host. Do not retain queued image bodies.
    private static readonly SemaphoreSlim DecoderSlots=new(2,2);
    public static void MapBusinessPhotoEndpoints(this WebApplication app)
    {
        var provider=app.MapGroup("/api/v1/operations/provider/businesses").WithTags("Business photos").RequireAuthorization(p=>p.RequireRole("provider"));
        var customer=app.MapGroup("/api/v1/operations/customer/businesses").WithTags("Business photos").RequireAuthorization(p=>p.RequireRole("customer"));
        provider.MapGet("/{id:guid}/photo",(Guid id,HttpContext http,CancellationToken ct)=>Read(id,http,false,ct));
        customer.MapGet("/{id:guid}/photo",(Guid id,HttpContext http,CancellationToken ct)=>Read(id,http,true,ct));
        provider.MapPost("/{id:guid}/photo",Upload);
        provider.MapDelete("/{id:guid}/photo",Remove);
    }

    private static async Task<IResult> Read(Guid id,HttpContext http,bool customer,CancellationToken ct)
    {
        if(!Resolve(http,out var actor,out var photos))return Results.StatusCode(503);
        var bytes=await photos!.ReadAsync(actor,id,customer,ct);
        if(bytes is null)return Results.NotFound();
        http.Response.Headers.CacheControl="private, no-store";
        http.Response.Headers["X-Content-Type-Options"]="nosniff";
        http.Response.Headers["Cross-Origin-Resource-Policy"]="same-origin";
        return Results.File(bytes,"image/jpeg");
    }

    private static async Task<IResult> Remove(Guid id,HttpContext http,CancellationToken ct)
    {
        if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
        if(!Resolve(http,out var actor,out var photos))return Results.StatusCode(503);
        return await photos!.RemoveAsync(actor,id,ct)?Results.NoContent():Results.NotFound();
    }

    private static async Task<IResult> Upload(Guid id,HttpContext http,CancellationToken ct)
    {
        if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
        if(!Resolve(http,out var actor,out var photos))return Results.StatusCode(503);
        if(!await photos!.IsOwnerAsync(actor,id,ct))return Results.NotFound();
        var contentType=http.Request.ContentType;
        if(!BusinessPhotoNormalizer.Supports(contentType))return Results.StatusCode(415);
        if(http.Request.ContentLength is >BusinessPhotoNormalizer.MaxInputBytes)return Results.StatusCode(413);
        if(!await DecoderSlots.WaitAsync(0,ct))return Results.StatusCode(429);
        try
        {
            using var bounded=new MemoryStream();
            var buffer=new byte[32768];
            int read;
            while((read=await http.Request.Body.ReadAsync(buffer,ct))!=0)
            {
                if(bounded.Length+read>BusinessPhotoNormalizer.MaxInputBytes)return Results.StatusCode(413);
                bounded.Write(buffer,0,read);
            }
            var jpeg=BusinessPhotoNormalizer.Normalize(bounded.ToArray(),contentType!);
            if(jpeg is null)return Results.BadRequest();
            return await photos.SaveAsync(actor,id,jpeg,ct)?Results.NoContent():Results.NotFound();
        }
        finally{DecoderSlots.Release();}
    }

    private static bool Resolve(HttpContext http,out Guid actor,out IBusinessPhotos? photos)
    {
        photos=http.RequestServices.GetService<IBusinessPhotos>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out actor)&&photos is not null;
    }
}
