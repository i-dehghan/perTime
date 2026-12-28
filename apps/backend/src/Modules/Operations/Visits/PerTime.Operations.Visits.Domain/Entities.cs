namespace PerTime.Operations;

public sealed class ServiceVisit
{
    public bool Revise(DateOnly date,TimeOnly? visitTime,DateOnly? next,string? note,ServiceRecurrence recurrence,DateTimeOffset now)
    {
        if(note?.Length>1000||recurrence.Calculate(date,visitTime,next,now) is not { } occurrence)return false;
        VisitedOn=date;BaseDue=occurrence.BaseDue;ProviderDue=occurrence.ProviderDue;Note=(note??"").Trim();
        RecurrenceCount=recurrence.Count;RecurrenceUnit=recurrence.Unit;
        VisitedAtUtc=occurrence.VisitedAtUtc;BaseDueAtUtc=occurrence.BaseDueAtUtc;ProviderDueAtUtc=occurrence.ProviderDueAtUtc;
        return true;
    }


    public Guid? CreationRequestId { get; internal set; }
    public Guid Id { get; internal set; }
    public Guid BusinessId { get; internal set; }
    public Guid CustomerRelationshipId { get; internal set; }
    public Guid BusinessServiceId { get; internal set; }
    public string ServiceName { get; internal set; } = "";
    public DateOnly VisitedOn { get; internal set; }
    public DateOnly BaseDue { get; internal set; }
    public DateOnly ProviderDue { get; internal set; }
    public int? RecurrenceCount { get; internal set; }
    public string? RecurrenceUnit { get; internal set; }
    public DateTimeOffset? VisitedAtUtc { get; internal set; }
    public DateTimeOffset? BaseDueAtUtc { get; internal set; }
    public DateTimeOffset? ProviderDueAtUtc { get; internal set; }
    public string Note { get; internal set; } = "";
    public DateTimeOffset CreatedUtc { get; internal set; }
}

public sealed class VisitFieldValue
{
    public Guid VisitId { get; internal set; }
    public Guid DefinitionId { get; internal set; }
    public int DefinitionVersion { get; internal set; }
    public string Label { get; internal set; } = "";
    public string Type { get; internal set; } = "";
    public bool Required { get; internal set; }
    public string OptionsJson { get; internal set; } = "[]";
    public string Value { get; internal set; } = "";
}

/// <summary>Independent optional service-field snapshot; both foreign keys bind
/// to the same service, and legacy category field snapshots remain unchanged.</summary>
public sealed class ServiceVisitFieldValue
{
    public Guid VisitId { get; internal set; }
    public Guid DefinitionId { get; internal set; }
    public Guid BusinessServiceId { get; internal set; }
    public string Label { get; internal set; } = "";
    public string Type { get; internal set; } = "";
    public string OptionsJson { get; internal set; } = "[]";
    public string Value { get; internal set; } = "";
}

public sealed class VisitDueOverride
{
    public Guid VisitId { get; internal set; }
    public Guid AccountId { get; internal set; }
    public DateOnly? OverrideDate { get; internal set; }
    public DateTimeOffset UpdatedUtc { get; internal set; }
}
