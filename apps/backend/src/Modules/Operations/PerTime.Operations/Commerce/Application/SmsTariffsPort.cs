namespace PerTime.Operations;

public sealed record SmsTariffView(string AmountRial, DateTimeOffset CreatedUtc);

/// <summary>Application boundary for SmsTariffs; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface ISmsTariffs
{
    Task<SmsTariffView?> CurrentAsync(CancellationToken ct);
    Task<SmsTariffView?> SaveAsync(Guid actor,string? amount,CancellationToken ct);
}
