using PerTime.Operations.Postgres;

namespace PerTime.Api;

public sealed record SmsReconciliationSettings(DateTimeOffset CutoverUtc,int PollSeconds);

/// <summary>Independent read-only transport: never calls send or releases a hold.
/// Only an exact provider local-ID match in a documented positive send state
/// can complete the pre-existing debit at its immutable tariff.</summary>
public sealed class SmsReconciliationWorker(IServiceScopeFactory scopes,ISmsStatusLookup lookup,SmsReconciliationSettings settings,
    ILogger<SmsReconciliationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(settings.PollSeconds));
        do
        {
            try{await RunPassAsync(stoppingToken);}
            catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){break;}
            catch(Exception error){logger.LogWarning("SMS reconciliation pass failed ({ErrorType}); holds retained.",error.GetType().Name);}
        }while(await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task RunPassAsync(CancellationToken ct)
    {
        var interval=TimeSpan.FromSeconds(settings.PollSeconds);
        await using var scan=scopes.CreateAsyncScope();
        var candidates=await scan.ServiceProvider.GetRequiredService<SmsOutbox>().StatusCandidatesAsync(settings.CutoverUtc,interval,ct);
        foreach(var id in candidates)
        {
            ct.ThrowIfCancellationRequested();
            await using var scope=scopes.CreateAsyncScope();
            var outbox=scope.ServiceProvider.GetRequiredService<SmsOutbox>();
            var claim=await outbox.ClaimStatusAsync(id,settings.CutoverUtc,interval,ct);
            if(claim is null)continue;
            try
            {
                var observation=await lookup.LookupAsync(claim.LocalId,ct);
                if(await outbox.CompleteStatusAsync(claim,observation,ct)==SmsReconciliationOutcome.Conflict)
                    logger.LogWarning("SMS reconciliation conflict; no automatic release or resend.");
            }
            catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}
            catch(Exception error){logger.LogWarning("SMS status lookup unavailable ({ErrorType}); hold retained.",error.GetType().Name);}
        }
    }
}
