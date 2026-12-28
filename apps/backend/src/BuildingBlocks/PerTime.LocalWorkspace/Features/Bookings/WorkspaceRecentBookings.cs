using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations.Bookings.Application;
using PerTime.Operations.Bookings.Domain;

internal static class WorkspaceRecentBookings
{
    private sealed record Row(int Id,int BusinessId,string BusinessName,string ServiceName,string Date,string Start,string End,string Status);
    private sealed class ReadStore(WorkspaceDb db,string customer,string mobile,bool legacy) : IRecentBookingReadStore
    {
        public async Task<List<RecentBookingItem>> FindAsync(RecentBookingWindow window,int skip,int take,CancellationToken ct)
        {
            var from=window.From.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            var through=window.Through.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            var rows=await db.Database.SqlQuery<Row>($"""
                SELECT q.Id,q.BusinessId,b.Name AS BusinessName,s.Name AS ServiceName,q.Date,q.Start,q.End,q.Status
                FROM DemoBookings q JOIN DemoBusinesses b ON b.Id=q.BusinessId
                JOIN DemoServices s ON s.Id=q.ServiceId AND s.BusinessId=q.BusinessId
                WHERE q.CustomerId={customer} AND q.Date>={from} AND q.Date<={through}
                AND EXISTS (SELECT 1 FROM DemoClientMobiles m WHERE m.ClientId=q.ClientId AND m.BusinessId=q.BusinessId AND m.Mobile={mobile}
                    AND ({legacy} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=m.ClientId)))
                ORDER BY q.Date DESC,q.Start DESC,q.Id DESC LIMIT {take} OFFSET {skip}
                """).ToListAsync(ct);
            return rows.Select(r=>new RecentBookingItem(r.Id.ToString(CultureInfo.InvariantCulture),r.BusinessId.ToString(CultureInfo.InvariantCulture),
                r.BusinessName,r.ServiceName,DateOnly.ParseExact(r.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture),
                TimeOnly.ParseExact(r.Start,"HH:mm",CultureInfo.InvariantCulture),TimeOnly.ParseExact(r.End,"HH:mm",CultureInfo.InvariantCulture),r.Status)).ToList();
        }
    }
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/customer/bookings/recent",async Task<IResult>(int? page,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            var customer=user.FindFirstValue(ClaimTypes.NameIdentifier);
            var mobile=WorkspaceIdentity.Mobile(user);
            if(string.IsNullOrEmpty(customer)||string.IsNullOrEmpty(mobile))return Results.Forbid();
            var number=page??1;if(number is <1 or >RecentCustomerBookings.LastPage)return Results.BadRequest();
            return Results.Ok(await new RecentCustomerBookings(new ReadStore(db,customer,mobile,WorkspaceIdentity.IsLegacy(user)),TimeProvider.System).ReadAsync(number,ct));
        }).RequireAuthorization(p=>p.RequireRole("customer"));
    }
}
