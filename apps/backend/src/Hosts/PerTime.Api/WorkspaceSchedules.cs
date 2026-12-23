using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

internal static class WorkspaceSchedules
{
    internal sealed record Day(bool Enabled,string Start,string End,bool Second,string Start2,string End2);
    internal sealed record Schedule(Day[] Days,string[] Holidays,int? SlotMinutes=null);
    public static Task<int> Initialize(WorkspaceDb db) => db.Database.ExecuteSqlRawAsync(
        "CREATE TABLE IF NOT EXISTS DemoWorkSchedules (BusinessId INTEGER PRIMARY KEY REFERENCES DemoBusinesses(Id), ScheduleJson TEXT NOT NULL)");
    internal static Schedule Empty() => new(Enumerable.Range(0,7).Select(_=>new Day(false,"09:00","13:00",false,"15:00","18:00")).ToArray(),[]);
    internal static async Task<Schedule> Read(WorkspaceDb db,int id,CancellationToken ct)
    {
        var json=await db.Database.SqlQuery<string>($"SELECT ScheduleJson AS Value FROM DemoWorkSchedules WHERE BusinessId={id}").SingleOrDefaultAsync(ct);
        var schedule=json is null?Empty():JsonSerializer.Deserialize<Schedule>(json)??Empty();
        return schedule with {SlotMinutes=schedule.SlotMinutes??BookingAvailability.DefaultSlotMinutes};
    }
    private static bool ValidTime(string? value)=>value is not null&&Regex.IsMatch(value,@"\A(?:[01][0-9]|2[0-3]):[0-5][0-9]\z");
    private static bool Before(string x,string y)=>string.CompareOrdinal(x,y)<0;
    internal static bool Valid(Schedule input) =>
        (input.SlotMinutes is null||BookingAvailability.ValidDuration(input.SlotMinutes.Value)) && input.Days is {Length:7} && input.Days.All(d=>d is not null && ValidTime(d.Start)&&ValidTime(d.End)&&ValidTime(d.Start2)&&ValidTime(d.End2)
            && (!d.Enabled || (Before(d.Start,d.End)&&(!d.Second||(Before(d.Start2,d.End2)&&string.CompareOrdinal(d.End,d.Start2)<=0)))))
        && input.Days.Any(d=>d.Enabled) && input.Holidays is {Length:<=366} && input.Holidays.Distinct().Count()==input.Holidays.Length
        && input.Holidays.All(h=>DateOnly.TryParseExact(h,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var date)&&date.Year is >=2000 and <=2100);
    internal static bool Available(Schedule schedule,DateOnly date,string start,string end)
    {
        if(!ValidTime(start)||!ValidTime(end)||!Before(start,end)||schedule.Holidays.Contains(date.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)))return false;
        var day=schedule.Days[((int)date.DayOfWeek+1)%7]; // Saturday=0
        return day.Enabled&&(Contains(day.Start,day.End,start,end)||(day.Second&&Contains(day.Start2,day.End2,start,end)));
    }
    private static bool Contains(string from,string until,string start,string end)=>string.CompareOrdinal(from,start)<=0&&string.CompareOrdinal(end,until)<=0;
    private static Task<bool> Owns(WorkspaceDb db,int id,ClaimsPrincipal user,CancellationToken ct) => db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoBusinesses WHERE Id={id} AND Owner={user.FindFirstValue(ClaimTypes.NameIdentifier)}").AnyAsync(ct);
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/businesses/{id:int}/work-schedule",async Task<IResult> (int id,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(!await Owns(db,id,user,ct))return Results.NotFound();
            return Results.Ok(await Read(db,id,ct));
        }).RequireAuthorization(p=>p.RequireRole("provider"));
        api.MapPost("/businesses/{id:int}/work-schedule",async Task<IResult> (int id,Schedule input,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(!await Owns(db,id,user,ct))return Results.NotFound();
            if(!Valid(input))return Results.BadRequest();
            var prior=await Read(db,id,ct);
            var json=JsonSerializer.Serialize(input with {Holidays=input.Holidays.Order().ToArray(),SlotMinutes=input.SlotMinutes??prior.SlotMinutes});
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoWorkSchedules(BusinessId,ScheduleJson) VALUES ({id},{json}) ON CONFLICT(BusinessId) DO UPDATE SET ScheduleJson=excluded.ScheduleJson",ct);
            return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("provider"));
    }
}
