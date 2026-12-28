namespace PerTime.Operations;

public sealed record AdminFundingTotal(string Gateway,string Purpose,long Count,string AmountRial);
public sealed record AdminSmsState(string State,long Count);
public sealed record AdminSmsReportRow(Guid Id,string Business,string State,string ChargeRial,DateTimeOffset CreatedUtc,DateTimeOffset? CompletedUtc,int? LastStatusCode);
public sealed record AdminFinancialReport(string From,string Through,DateTimeOffset AsOfUtc,
    string WalletBalanceRial,string ReservedRial,string AvailableRial,string SmsSettledRial,string? CurrentTariffRial,
    List<AdminFundingTotal> VerifiedFunding,List<AdminSmsState> SmsStates,long SmsAttemptCount,
    List<AdminSmsReportRow> SmsRows,int Page,int Size);

/// <summary>Application boundary for AdminFinancialReports; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IAdminFinancialReports
{
    Task<AdminFinancialReport?> ReadAsync(Guid actor,int days,int page,int size,CancellationToken ct);
}
