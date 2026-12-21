using PerTime.Operations.Postgres;
using System.Diagnostics;

namespace PerTime.Api;

internal sealed class InternalReminderWorker(
    IServiceScopeFactory scopes, IConfiguration configuration, ILogger<InternalReminderWorker> logger, ReminderWorkerMetrics metrics) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var seconds = configuration.GetValue<int?>("Operations:InternalReminderIntervalSeconds");
        if (seconds is null or < 30 or > 86400)
            throw new InvalidOperationException("Set Operations:InternalReminderIntervalSeconds between 30 and 86400 when enabling the worker.");
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(seconds.Value));
        do
        {
            var watch=Stopwatch.StartNew();
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var generator = scope.ServiceProvider.GetRequiredService<InternalReminderGenerator>();
                var created = await generator.GenerateAsync(stoppingToken);
                created += await scope.ServiceProvider.GetRequiredService<CapacityAlerts>().GenerateAsync(stoppingToken);
                metrics.RecordSuccess(created,watch.Elapsed.TotalMilliseconds);
                if (created > 0) logger.LogInformation("Generated {Count} internal reminders.", created);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception error)
            {
                // A failed pass is retried at the next interval; no message body or account data in logs.
                metrics.RecordFailure(watch.Elapsed.TotalMilliseconds);
                logger.LogWarning("Internal reminder pass failed ({ErrorType}); will retry.", error.GetType().Name);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
