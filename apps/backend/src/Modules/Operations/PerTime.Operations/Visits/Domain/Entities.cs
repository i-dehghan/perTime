namespace PerTime.Operations;

public sealed class ServiceVisit
{
    public Guid? CreationRequestId { get; set; }
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public Guid CustomerRelationshipId { get; set; }
    public Guid BusinessServiceId { get; set; }
    public string ServiceName { get; set; } = "";
    public DateOnly VisitedOn { get; set; }
    public DateOnly BaseDue { get; set; }
    public DateOnly ProviderDue { get; set; }
    public int? RecurrenceCount { get; set; }
    public string? RecurrenceUnit { get; set; }
    public DateTimeOffset? VisitedAtUtc { get; set; }
    public DateTimeOffset? BaseDueAtUtc { get; set; }
    public DateTimeOffset? ProviderDueAtUtc { get; set; }
    public string Note { get; set; } = "";
    public DateTimeOffset CreatedUtc { get; set; }
}

public sealed class VisitFieldValue
{
    public Guid VisitId { get; set; }
    public Guid DefinitionId { get; set; }
    public int DefinitionVersion { get; set; }
    public string Label { get; set; } = "";
    public string Type { get; set; } = "";
    public bool Required { get; set; }
    public string OptionsJson { get; set; } = "[]";
    public string Value { get; set; } = "";
}

/// <summary>Independent optional service-field snapshot; both foreign keys bind
/// to the same service, and legacy category field snapshots remain unchanged.</summary>
public sealed class ServiceVisitFieldValue
{
    public Guid VisitId { get; set; }
    public Guid DefinitionId { get; set; }
    public Guid BusinessServiceId { get; set; }
    public string Label { get; set; } = "";
    public string Type { get; set; } = "";
    public string OptionsJson { get; set; } = "[]";
    public string Value { get; set; } = "";
}

public sealed class VisitDueOverride
{
    public Guid VisitId { get; set; }
    public Guid AccountId { get; set; }
    public DateOnly? OverrideDate { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; }
}
