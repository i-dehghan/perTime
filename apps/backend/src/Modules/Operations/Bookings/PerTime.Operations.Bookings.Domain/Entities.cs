namespace PerTime.Operations;

public sealed class WorkInterval
{
    public static WorkInterval Create(Guid business,int weekday,int ordinal,TimeOnly start,TimeOnly end)
    {
        if(weekday is <0 or >6||ordinal is <1 or >2)throw new ArgumentException("Invalid interval identity.");
        var row=new WorkInterval{Id=Guid.NewGuid(),BusinessId=business,Weekday=weekday,Ordinal=ordinal};
        if(!row.Revise(start,end))throw new ArgumentException("Invalid interval bounds.");
        return row;
    }
    public bool Revise(TimeOnly start,TimeOnly end)
    {
        if(start>=end)return false;
        Start=start;End=end;IsActive=true;return true;
    }
    public void Deactivate()=>IsActive=false;


    public Guid Id { get; internal set; }
    public Guid BusinessId { get; internal set; }
    public int Weekday { get; internal set; }
    public int Ordinal { get; internal set; }
    public bool IsActive { get; internal set; } = true;
    public TimeOnly Start { get; internal set; }
    public TimeOnly End { get; internal set; }
}

public sealed class Holiday
{
    public static Holiday Declare(Guid business,DateOnly date)
    {
        if(date.Year is <2000 or >2100)throw new ArgumentException("Invalid holiday.");
        return new(){BusinessId=business,Date=date,IsActive=true};
    }
    public void SetObserved(bool observed)=>IsActive=observed;


    public bool IsActive { get; internal set; } = true;
    public Guid BusinessId { get; internal set; }
    public DateOnly Date { get; internal set; }
}

public sealed class Booking
{
    public static Booking Request(Guid id,Guid business,Guid relationship,Guid service,DateOnly date,TimeOnly start,TimeOnly end,DateTimeOffset now)
    {
        if(start>=end)throw new ArgumentException("Booking must end after it starts.");
        return new(){Id=id,BusinessId=business,CustomerRelationshipId=relationship,BusinessServiceId=service,
            Date=date,Start=start,End=end,CreatedUtc=now,Status="pending"};
    }

    public BookingTransition PlanChange(bool provider,string action,bool hasRescheduleSlot) =>
        BookingLifecycle.Evaluate(Status,provider,action,hasRescheduleSlot);

    public BookingTransitionOutcome ApplyChange(bool provider,string action,bool availabilityConfirmed,
        DateOnly? date=null,TimeOnly? start=null,TimeOnly? end=null)
    {
        var complete=date.HasValue&&start.HasValue&&end.HasValue;
        var plan=PlanChange(provider,action,complete);
        if(plan.Outcome!=BookingTransitionOutcome.Change)return plan.Outcome;
        if(plan.RequiresAvailability&&!availabilityConfirmed)return BookingTransitionOutcome.Conflict;
        if(action=="rescheduled")
        {
            if(!complete||start!.Value>=end!.Value)return BookingTransitionOutcome.Invalid;
            Date=date!.Value;Start=start.Value;End=end.Value;
        }
        Status=plan.NextStatus!;
        return BookingTransitionOutcome.Change;
    }


    public Guid Id { get; internal set; }
    public Guid BusinessId { get; internal set; }
    public Guid CustomerRelationshipId { get; internal set; }
    public Guid BusinessServiceId { get; internal set; }
    public DateOnly Date { get; internal set; }
    public TimeOnly Start { get; internal set; }
    public TimeOnly End { get; internal set; }
    public string Status { get; internal set; } = "pending";
    public DateTimeOffset CreatedUtc { get; internal set; }
}

public sealed class BookingEvent
{
    public Guid Id { get; internal set; }
    public Guid BookingId { get; internal set; }
    public Guid ActorAccountId { get; internal set; }
    public string Action { get; internal set; } = "";
    public DateOnly Date { get; internal set; }
    public TimeOnly Start { get; internal set; }
    public TimeOnly End { get; internal set; }
    public DateTimeOffset CreatedUtc { get; internal set; }
}

public sealed class CapacityWatch
{
    public Guid Id { get; internal set; }
    public Guid BusinessId { get; internal set; }
    public Guid CustomerRelationshipId { get; internal set; }
    public Guid CustomerAccountId { get; internal set; }
    public Guid BusinessServiceId { get; internal set; }
    public DateOnly Date { get; internal set; }
    public TimeOnly Start { get; internal set; }
    public TimeOnly End { get; internal set; }
    public bool IsActive { get; internal set; } = true;
    public DateTimeOffset CreatedUtc { get; internal set; }
    public DateTimeOffset? FulfilledUtc { get; internal set; }
}
