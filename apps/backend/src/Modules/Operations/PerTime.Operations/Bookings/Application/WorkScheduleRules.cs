using System.Globalization;

namespace PerTime.Operations;

/// <summary>Validate the proposed schedule independently of persistence. Reservations are
/// reloaded under the adapter's transaction before the same coverage rule is applied.</summary>
public static class WorkScheduleRules
{
    private static bool Parse(string? value,out TimeOnly time)=>TimeOnly.TryParseExact(value,"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out time);
    public static bool Normalize(WorkSchedule schedule,out List<(int Day,int Ordinal,TimeOnly Start,TimeOnly End)> intervals)
    {
        intervals=[];
        if(schedule.Days is not {Length:7}||schedule.Holidays is not {Length:<=366}||
          schedule.Holidays.Distinct().Count()!=schedule.Holidays.Length||schedule.Holidays.Any(h=>h.Year is <2000 or >2100))return false;
        for(var i=0;i<7;i++)
        {
            var day=schedule.Days[i];
            if(day is null)return false;
            if(!day.Enabled)continue;
            if(!Parse(day.Start,out var first)||!Parse(day.End,out var end)||first>=end)return false;
            intervals.Add((i,1,first,end));
            if(!day.Second)continue;
            if(!Parse(day.Start2,out var second)||!Parse(day.End2,out var secondEnd)||second>=secondEnd||end>second)return false;
            intervals.Add((i,2,second,secondEnd));
        }
        return intervals.Count>0;
    }

    public static bool Covers(DateOnly date,TimeOnly start,TimeOnly end,DateOnly[] holidays,
        List<(int Day,int Ordinal,TimeOnly Start,TimeOnly End)> proposed) =>
        !holidays.Contains(date)&&proposed.Any(i=>i.Day==((int)date.DayOfWeek+1)%7&&i.Start<=start&&i.End>=end);
}
