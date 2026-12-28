namespace PerTime.Operations;

/// <summary>Central ticket commands validate role-specific actions and idempotency keys;
/// the transactional port enforces owner scope, replay identity and current ticket state.</summary>
public sealed class SupportUseCases(ISupportTickets store)
{
    public Task<TicketResult> CreateAsync(Guid actor,string role,Guid? business,Guid request,string subject,string body,CancellationToken ct)=>
        TicketLifecycle.CanOpen(role)&&request!=Guid.Empty&&TicketLifecycle.ValidText(subject,160)&&TicketLifecycle.ValidText(body,4000)
        ?store.CreateAsync(actor,role,business,request,subject.Trim(),body.Trim(),ct):Invalid();
    public Task<TicketResult> ReplyAsync(Guid actor,string role,Guid id,Guid request,string body,CancellationToken ct)=>
        request!=Guid.Empty&&TicketLifecycle.ValidText(body,4000)?store.ReplyAsync(actor,role,id,request,body.Trim(),ct):Invalid();
    public Task<TicketResult> ChangeStatusAsync(Guid actor,string role,Guid id,string state,CancellationToken ct)=>
        TicketLifecycle.CanRequestStatus(role,state)?store.ChangeStatusAsync(actor,role,id,state,ct):Invalid();
    public Task<List<TicketView>> ListAsync(Guid actor,string role,int skip,int take,CancellationToken ct)=>store.ListAsync(actor,role,skip,take,ct);
    public Task<TicketDetail?> GetAsync(Guid actor,string role,Guid id,int skip,int take,CancellationToken ct)=>store.GetAsync(actor,role,id,skip,take,ct);
    public static bool TryPage(int? page,int? size,out int skip,out int take)
    {
        var number=page??1;take=size??50;skip=0;
        if(number is <1 or >10000||take is <1 or >100)return false;
        skip=(number-1)*take;return true;
    }
    private static Task<TicketResult> Invalid()=>Task.FromResult(new TicketResult(TicketOutcome.Invalid));
}
