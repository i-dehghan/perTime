using PerTime.Identity;
using PerTime.Operations.Postgres;

namespace PerTime.Api;

public sealed record SmsDispatchSettings(DateTimeOffset CutoverUtc,long SingleMessageChargeRial,int PollSeconds);

/// <summary>Disabled unless explicitly configured and independently activated. Each operation is
/// committed before external I/O. Any uncertain result retains funds and is not resent.
/// Provider acknowledgement means accepted by provider, not confirmed handset delivery.</summary>
public sealed class SmsDispatchWorker(IServiceScopeFactory scopes,IReminderSmsDelivery delivery,SmsDispatchSettings settings,
    ILogger<SmsDispatchWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(settings.PollSeconds));
        do
        {
            try{await RunPassAsync(stoppingToken);}
            catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){break;}
            catch(Exception error){logger.LogWarning("SMS outbox pass failed ({ErrorType}). Existing claims are not retried.",error.GetType().Name);}
        }while(await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task RunPassAsync(CancellationToken ct)
    {
        var cursor=Guid.Empty;
        while(true)
        {
            await using var scan=scopes.CreateAsyncScope();
            var candidates=await scan.ServiceProvider.GetRequiredService<SmsOutbox>().CandidatesAsync(settings.CutoverUtc,cursor,100,ct);
            if(candidates.Count==0)return;
            foreach(var notification in candidates)
            {
                ct.ThrowIfCancellationRequested();
                await using var scope=scopes.CreateAsyncScope();
                var outbox=scope.ServiceProvider.GetRequiredService<SmsOutbox>();
                var claim=await outbox.ClaimAsync(notification,settings.SingleMessageChargeRial,settings.CutoverUtc,ct);
                if(claim is null)continue;
                try
                {
                    if(!IranianMobileNumber.TryParse(claim.Mobile,out var mobile))throw new SmsTransportException("Invalid notification destination.");
                    var providerId=await delivery.SendReminderAsync(mobile!,claim.Message,claim.LocalId,ct);
                    if(await outbox.AcceptAsync(claim.Id,providerId,ct)!=WalletOutcome.Saved)
                        throw new SmsTransportException("SMS acceptance needs reconciliation.");
                }
                catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}
                catch(Exception error)
                {
                    await outbox.MarkUnknownAsync(claim.Id,ct);
                    logger.LogWarning("SMS claim outcome needs reconciliation ({ErrorType}). No automatic retry.",error.GetType().Name);
                }
            }
            cursor=candidates[^1];
        }
    }
}
