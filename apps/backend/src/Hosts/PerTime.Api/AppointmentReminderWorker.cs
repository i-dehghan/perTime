using PerTime.Operations.Postgres;
namespace PerTime.Api;

/// <summary>Internal appointment reminder generation is non-billable. External
/// SMS and push dispatch have separate, explicitly enabled transport workers.</summary>
internal sealed class AppointmentReminderWorker(IServiceScopeFactory scopes,IConfiguration configuration,ILogger<AppointmentReminderWorker> logger):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var seconds=configuration.GetValue("Operations:AppointmentReminderIntervalSeconds",60);
        if(seconds is <30 or >3600)throw new InvalidOperationException("Set Operations:AppointmentReminderIntervalSeconds between 30 and 3600.");
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(seconds));
        do
        {
            try
            {
                await using var scope=scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<AppointmentReminderStore>().GenerateAsync(stoppingToken);
            }
            catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){break;}
            catch(Exception e){logger.LogWarning("Appointment reminder pass failed ({ErrorType}). Will retry.",e.GetType().Name);}
        }while(await timer.WaitForNextTickAsync(stoppingToken));
    }
}
