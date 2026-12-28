namespace PerTime.Operations;

public sealed class ServiceCategory
{
    public Guid Id { get; set; }
    public Guid? ParentId { get; set; }
    public int? DefaultIntervalDays { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public sealed class BusinessService
{
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public Guid CategoryId { get; set; }
    public string Name { get; set; } = "";
    // Legacy storage/wire name; amount is interpreted with RecurrenceUnit.
    public int IntervalDays { get; set; }
    public string RecurrenceUnit { get; set; } = ServiceRecurrence.Day;
    // Null inherits the business schedule slot duration for legacy services.
    public int? DurationMinutes { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class FieldDefinition
{
    public Guid Id { get; set; }
    public Guid CategoryId { get; set; }
    public string Label { get; set; } = "";
    public string Type { get; set; } = "";
    public bool Required { get; set; }
    public string OptionsJson { get; set; } = "[]";
    public int Version { get; set; } = 1;
    public bool IsActive { get; set; } = true;
}

/// <summary>Immutable provider-owned optional field definition for one offered service.
/// Activation changes are separate from definition identity and historical snapshots.</summary>
public sealed class ServiceFieldDefinition
{
    public Guid Id { get; set; }
    public Guid BusinessServiceId { get; set; }
    public string Label { get; set; } = "";
    public string Type { get; set; } = "";
    public string OptionsJson { get; set; } = "[]";
    public bool IsActive { get; set; } = true;
}
