using PerTime.Operations;
using WebPushEncoding = PerTime.Operations.Postgres.WebPushEncoding;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace PerTime.Api;

internal sealed record AppointmentPushSettings(string PublicKey,string PrivateKey,string Subject,DateTimeOffset CutoverUtc,int PollSeconds);
internal sealed class AppointmentPushWorker(IServiceScopeFactory scopes,AppointmentPushSettings settings,TimeProvider clock,ILogger<AppointmentPushWorker> logger):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(settings.PollSeconds));
        using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(15)};
        do
        {
            try{await RunPassAsync(client,stoppingToken);}
            catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){break;}
            catch(Exception e){logger.LogWarning("Appointment push pass failed ({ErrorType}).",e.GetType().Name);}
        }while(await timer.WaitForNextTickAsync(stoppingToken));
    }
    private async Task RunPassAsync(HttpClient client,CancellationToken ct)
    {
        Guid afterNotice=default,afterSubscription=default;
        for(;;)
        {
            await using var scan=scopes.CreateAsyncScope();
            var candidates=await scan.ServiceProvider.GetRequiredService<IAppointmentPushStore>().CandidatesAsync(settings.CutoverUtc,afterNotice,afterSubscription,ct);
            if(candidates.Count==0)return;
            foreach(var candidate in candidates)
            {
                ct.ThrowIfCancellationRequested();
                await using var scope=scopes.CreateAsyncScope();
                var store=scope.ServiceProvider.GetRequiredService<IAppointmentPushStore>();
                var claim=await store.ClaimAsync(candidate,settings.CutoverUtc,ct);
                if(claim is null)continue;
                string outcome;
                try{outcome=await SendAsync(client,claim,ct);}
                catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}
                catch(Exception e){outcome="unknown";logger.LogWarning("Push claim outcome unknown ({ErrorType}). No automatic retry.",e.GetType().Name);}
                await store.CompleteAsync(claim,outcome,ct);
            }
            if(candidates.Count<100)return;
            afterNotice=candidates[^1].NotificationId;afterSubscription=candidates[^1].SubscriptionId;
        }
    }
    private async Task<string> SendAsync(HttpClient client,PushReminderClaim claim,CancellationToken ct)
    {
        var destination=claim.Destination;
        if(!WebPushEncoding.ValidDestination(destination))return "failed";
        var seconds=(int)Math.Min(3600,(claim.ExpiresUtc-clock.GetUtcNow()).TotalSeconds);
        if(seconds<=0)return "failed";
        // Never expose booked time, business or user identity on a locked or shared device.
        var payload=JsonSerializer.SerializeToUtf8Bytes(new {notification=new {
            title="پرتایم",body="زمان یادآوری یکی از نوبت‌های شماست. برای جزئیات وارد حساب شوید.",
            icon="/icons/pertime-192.png",data=new {onActionClick=new Dictionary<string,object>{{"default",new {operation="openWindow",url="/#/customer/appointments"}}}}
        }});
        using var request=new HttpRequestMessage(HttpMethod.Post,destination.Endpoint);
        request.Content=new ByteArrayContent(WebPushEncoding.Encrypt(destination,payload));
        request.Content.Headers.ContentType=new MediaTypeHeaderValue("application/octet-stream");
        request.Content.Headers.ContentEncoding.Add("aes128gcm");
        request.Headers.TryAddWithoutValidation("Authorization",WebPushEncoding.Vapid(destination.Endpoint,settings.PublicKey,settings.PrivateKey,settings.Subject,clock.GetUtcNow()));
        request.Headers.TryAddWithoutValidation("TTL",seconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
        request.Headers.TryAddWithoutValidation("Urgency","normal");
        using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);
        // Explicit rate-limit is a non-acceptance; only this known retryable response
        // is retried. Network failures, 5xx and process crashes have uncertain outcomes.
        return (int)response.StatusCode switch{200 or 201 or 202 or 204=>"accepted",404 or 410=>"gone",429=>"retry",>=500=>"unknown",_=>"failed"};
    }
}
