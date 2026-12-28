namespace PerTime.Operations;

public sealed class ServiceCategory
{
    public static bool ValidName(string? value)=>value?.Trim() is {Length:>0 and <=120} text&&!text.Any(char.IsControl);
    public bool Revise(string? name,Guid? parent,int? defaultIntervalDays,bool updateDetails)
    {
        if(!ValidName(name)||defaultIntervalDays is <1 or >3650||updateDetails&&parent==Id)return false;
        if(updateDetails){ParentId=parent;DefaultIntervalDays=defaultIntervalDays;}
        Name=name!.Trim();return true;
    }


    public Guid Id { get; internal set; }
    public Guid? ParentId { get; internal set; }
    public int? DefaultIntervalDays { get; internal set; }
    public string Name { get; internal set; } = "";
    public bool IsActive { get; internal set; } = true;
}

public sealed class BusinessService
{
    public bool Revise(string? name,int count,string? unit,int? durationMinutes=null)
    {
        if(!ServiceCategory.ValidName(name)||count is <1 or >3650||
           durationMinutes is int duration&&duration!=0&&!BookingDuration.IsValid(duration)||
           unit is null&&RecurrenceUnit!=ServiceRecurrence.Day&&IntervalDays!=count||
           ServiceRecurrence.Create(count,unit??RecurrenceUnit) is not { } recurrence)return false;
        Name=name!.Trim();IntervalDays=recurrence.Count;RecurrenceUnit=recurrence.Unit;
        if(durationMinutes.HasValue)DurationMinutes=durationMinutes==0?null:durationMinutes;
        return true;
    }


    public Guid Id { get; internal set; }
    public Guid BusinessId { get; internal set; }
    public Guid CategoryId { get; internal set; }
    public string Name { get; internal set; } = "";
    // Legacy storage/wire name; amount is interpreted with RecurrenceUnit.
    public int IntervalDays { get; internal set; }
    public string RecurrenceUnit { get; internal set; } = ServiceRecurrence.Day;
    // Null inherits the business schedule slot duration for legacy services.
    public int? DurationMinutes { get; internal set; }
    public bool IsActive { get; internal set; } = true;
}

public sealed class FieldDefinition
{
    public Guid Id { get; internal set; }
    public Guid CategoryId { get; internal set; }
    public string Label { get; internal set; } = "";
    public string Type { get; internal set; } = "";
    public bool Required { get; internal set; }
    public string OptionsJson { get; internal set; } = "[]";
    public int Version { get; internal set; } = 1;
    public bool IsActive { get; internal set; } = true;
}

/// <summary>Immutable provider-owned optional field definition for one offered service.
/// Activation changes are separate from definition identity and historical snapshots.</summary>
public sealed class ServiceFieldDefinition
{
    public Guid Id { get; internal set; }
    public Guid BusinessServiceId { get; internal set; }
    public string Label { get; internal set; } = "";
    public string Type { get; internal set; } = "";
    public string OptionsJson { get; internal set; } = "[]";
    public bool IsActive { get; internal set; } = true;
}
