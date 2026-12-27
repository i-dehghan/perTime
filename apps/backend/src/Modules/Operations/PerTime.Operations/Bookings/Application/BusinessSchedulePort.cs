namespace PerTime.Operations;

public sealed record ScheduleDay(bool Enabled,string Start,string End,bool Second,string Start2,string End2);
public sealed record WorkSchedule(ScheduleDay[] Days,DateOnly[] Holidays,int? SlotMinutes=null);

/// <summary>Application boundary for BusinessSchedule; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IBusinessSchedule
{
    Task<WorkSchedule?> ReadAsync(Guid owner,Guid business,CancellationToken ct);
    Task<BookingOutcome> SaveAsync(Guid owner,Guid business,WorkSchedule schedule,CancellationToken ct);
}
