namespace PerTime.Operations;

public enum SettingsOutcome { Saved, NotFound, Invalid }
public interface IPlatformReminderSettings
{
    Task<int?> DefaultLeadDaysAsync(CancellationToken ct);
    Task<SettingsOutcome> SaveAsync(Guid admin,PlatformSettings? settings,CancellationToken ct);
}

/// <summary>Administrative setting commands remain scoped by the adapter. The clock is
/// used only to build a domain-validated singleton on updates.</summary>
public sealed class PlatformReminderUseCases(IPlatformReminderSettings store,TimeProvider clock)
{
    public Task<int?> DefaultLeadDaysAsync(CancellationToken ct)=>store.DefaultLeadDaysAsync(ct);
    public Task<SettingsOutcome> SaveAsync(Guid admin,int days,CancellationToken ct)=>store.SaveAsync(admin,PlatformSettings.NewReminderDefault(admin,days,clock.GetUtcNow()),ct);
}

public sealed class AdministrationQueries(IAdminReports store)
{
    public Task<AdminSummary?> SummaryAsync(Guid actor,CancellationToken ct)=>store.SummaryAsync(actor,ct);
    public Task<List<AdminReportRow>?> RowsAsync(Guid actor,string kind,int skip,int take,CancellationToken ct)=>store.RowsAsync(actor,kind,skip,take,ct);
    public static bool TryPage(int? page,int? size,out int skip,out int take)
    {
        var number=page??1;take=size??50;skip=0;
        if(number is <1 or >10000||take is <1 or >100)return false;
        skip=(number-1)*take;return true;
    }
}
