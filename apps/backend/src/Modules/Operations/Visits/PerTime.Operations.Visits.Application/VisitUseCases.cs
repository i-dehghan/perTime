namespace PerTime.Operations;

public sealed class VisitUseCases(IProviderVisits store,TimeProvider clock)
{
    public static bool ValidInput(ProductionVisitInput input,DateTimeOffset now)=>
        input.Date.Year>=2000&&input.Date<=ServiceRecurrence.Today(now)&&
        (input.NextDate is not {} next||next>input.Date&&next.Year<=2100)&&
        input.Note?.Length is not >1000&&
        (input.Id!=null||input.RequestId is {} request&&request!=Guid.Empty)&&
        input.Fields?.Length is not >200&&input.Fields?.Any(f=>f is null)!=true;
    public Task<VisitResult> SaveAsync(Guid owner,Guid business,ProductionVisitInput input,CancellationToken ct)=>
        ValidInput(input,clock.GetUtcNow())?store.SaveAsync(owner,business,input,ct):Task.FromResult(new VisitResult(VisitOutcome.Invalid));
    public Task<List<VisitDetails>?> ProviderHistoryAsync(Guid actor,Guid business,int skip,int take,CancellationToken ct)=>store.ProviderHistoryAsync(actor,business,skip,take,ct);
    public Task<List<CustomerVisitDetail>?> CustomerHistoryAsync(Guid actor,Guid business,int skip,int take,CancellationToken ct)=>store.CustomerHistoryAsync(actor,business,skip,take,ct);
}
