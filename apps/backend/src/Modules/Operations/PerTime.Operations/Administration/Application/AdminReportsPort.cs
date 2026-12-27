namespace PerTime.Operations;

public sealed record AdminReportRow(Guid Id,string Name,string Detail,string Status,string Date,string? RecurrenceUnit=null);
public sealed record AdminSeriesDay(string Date,int Visits,int Bookings);
public sealed record AdminCount(string Label,int Total);
public sealed record AdminSummary(int Customers,int Businesses,int Visits,int Bookings,List<AdminSeriesDay> Series,
    List<AdminCount> Statuses,List<AdminCount> Cities,List<AdminReportRow> Recent);

/// <summary>Application boundary for AdminReports; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IAdminReports
{
    Task<AdminSummary?> SummaryAsync(Guid actor,CancellationToken ct);
    Task<List<AdminReportRow>?> RowsAsync(Guid actor,string kind,int skip,int take,CancellationToken ct);
}
