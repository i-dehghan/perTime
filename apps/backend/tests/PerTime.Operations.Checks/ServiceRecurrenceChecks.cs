using PerTime.Operations;
using System.Globalization;

internal static class ServiceRecurrenceChecks
{
    internal static void Run()
    {
        static void Assert(bool condition,string message) { if(!condition)throw new Exception(message); }
        var calendar=new PersianCalendar();
        DateOnly Persian(int year,int month,int day)=>DateOnly.FromDateTime(calendar.ToDateTime(year,month,day,0,0,0,0));
        var now=new DateTimeOffset(2026,12,27,17,0,0,TimeSpan.Zero);
        var leap=Persian(1403,12,30);
        var year=ServiceRecurrence.Create(1,"year")!.Calculate(leap,null,null,now);
        Assert(year?.BaseDue==Persian(1404,12,29),"Persian leap-year recurrence must clamp to Esfand's last valid day.");
        var month=ServiceRecurrence.Create(1,"month")!.Calculate(Persian(1404,6,31),null,null,now);
        Assert(month?.BaseDue==Persian(1404,7,30),"Persian month recurrence must use calendar months, not 30-day approximations.");
        var day=ServiceRecurrence.Create(30)!.Calculate(leap,null,null,now);
        Assert(day?.BaseDue==leap.AddDays(30)&&day.VisitedAtUtc is null,"Legacy day recurrence is unchanged.");
        var visit=new DateOnly(2026,12,26);
        var hour=ServiceRecurrence.Create(2,"hour")!.Calculate(visit,new(10,15),null,now);
        Assert(hour?.BaseDue==visit&&hour.BaseDueAtUtc-hour.VisitedAtUtc==TimeSpan.FromHours(2)
            &&ServiceRecurrence.LocalTime(hour.BaseDueAtUtc!.Value)==new TimeOnly(12,15),"Hourly recurrence must preserve exact same-day due.");
        var midnight=ServiceRecurrence.Create(2,"hour")!.Calculate(visit,new(23,30),null,now);
        Assert(midnight?.BaseDue==visit.AddDays(1)&&ServiceRecurrence.LocalTime(midnight.BaseDueAtUtc!.Value)==new TimeOnly(1,30),"Hour must cross midnight accurately.");
        var shifted=ServiceRecurrence.Create(2,"hour")!.Calculate(visit,new(10,15),visit.AddDays(2),now);
        Assert(shifted?.ProviderDue==visit.AddDays(2)&&ServiceRecurrence.LocalTime(shifted.ProviderDueAtUtc!.Value)==new TimeOnly(12,15),"Manual date must retain exact due time.");
        Assert(ServiceRecurrence.Create(2,"hour")!.Calculate(visit,null,null,now) is null,"Hourly visit time required.");
        Assert(ServiceRecurrence.Create(2,"hour")!.Calculate(ServiceRecurrence.Today(now),new(23,59),null,now) is null,"Future visit time must be rejected.");
        Assert(ServiceRecurrence.Create(121,"month") is null&&ServiceRecurrence.Create(11,"year") is null&&ServiceRecurrence.Create(0,"hour") is null&&ServiceRecurrence.Create(1,"days") is null,"Invalid recurrence ranges/units accepted.");
        Console.WriteLine("Exact Persian calendar day/month/year and elapsed Tehran hourly recurrence checks passed.");
    }
}
