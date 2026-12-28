using PerTime.Operations;
using PerTime.Notifications.Transport;

namespace PerTime.Api;

internal static class NotificationComposition
{
    internal static void AddReminderWorkers(this IServiceCollection services, IConfiguration configuration,
        string connection, bool pushEnabled, bool reminderEnabled, bool reconciliationEnabled)
    {
        if(configuration.GetValue("Operations:AppointmentReminderWorkerEnabled",true))services.AddHostedService<AppointmentReminderWorker>();
        if(pushEnabled)
        {
            if(SandboxAuthenticationConfiguration.IsDedicatedDatabase(connection))throw new InvalidOperationException("Real push is not allowed against an isolated sandbox database.");
            var publicKey=configuration["WebPush:PublicKey"]??"";var privateKey=configuration["WebPush:PrivateKey"]??"";var subject=configuration["WebPush:Subject"]??"";
            var interval=configuration.GetValue<int?>("WebPush:PollSeconds");
            if(interval is null or <30 or >86400||!DateTimeOffset.TryParse(configuration["WebPush:CutoverUtc"],System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var cutover)||cutover.Offset!=TimeSpan.Zero)
                throw new InvalidOperationException("Enabled push requires approved VAPID configuration, UTC cutover and polling interval.");
            try{_ = WebPushEncoding.Vapid("https://fcm.googleapis.com/configuration-check",publicKey,privateKey,subject,DateTimeOffset.UtcNow);}
            catch(Exception e) when(e is ArgumentException or FormatException or System.Security.Cryptography.CryptographicException){throw new InvalidOperationException("Invalid web push VAPID configuration.");}
            services.AddSingleton(new AppointmentPushSettings(publicKey,privateKey,subject,cutover,interval.Value));
            services.AddSingleton(new PushPublicConfiguration(publicKey));
            services.AddHostedService<AppointmentPushWorker>();
        }
        if (configuration.GetValue<bool>("Operations:InternalReminderWorkerEnabled"))
        {
            services.AddSingleton<ReminderWorkerMetrics>();
            services.AddHostedService<InternalReminderWorker>();
        }
        if(reminderEnabled)
        {
            var apiKey=configuration["Kavenegar:ApiKey"];
            var sender=configuration["Kavenegar:Sender"];
            var cutoverText=configuration["Kavenegar:ReminderCutoverUtc"];
            var interval=configuration.GetValue<int?>("Kavenegar:ReminderPollSeconds");
            if(string.IsNullOrWhiteSpace(apiKey)||apiKey.Length>256||!apiKey.All(char.IsAsciiLetterOrDigit)||string.IsNullOrWhiteSpace(sender)||
               !DateTimeOffset.TryParse(cutoverText,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var cutover)||
               cutover.Offset!=TimeSpan.Zero||interval is null or <30 or >86400)
                throw new InvalidOperationException("Enabled SMS reminders require approved sender, secret, cutover and polling interval.");
            services.AddSingleton(new SmsDispatchSettings(cutover,interval.Value));
            services.AddSingleton<IReminderSmsDelivery>(_=>new KavenegarSms(CreateSmsClient(),apiKey,"",sender));
            services.AddHostedService<SmsDispatchWorker>();
        }
        if(reconciliationEnabled)
        {
            var apiKey=configuration["Kavenegar:ApiKey"];
            var cutoverText=configuration["Kavenegar:ReminderCutoverUtc"];
            var interval=configuration.GetValue<int?>("Kavenegar:ReconciliationPollSeconds");
            if(string.IsNullOrWhiteSpace(apiKey)||apiKey.Length>256||!apiKey.All(char.IsAsciiLetterOrDigit)||
                !DateTimeOffset.TryParse(cutoverText,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var cutover)||
                cutover.Offset!=TimeSpan.Zero||interval is null or <60 or >1800)
                throw new InvalidOperationException("Enabled SMS reconciliation requires approved secret, cutover and polling interval.");
            services.AddSingleton(new SmsReconciliationSettings(cutover,interval.Value));
            services.AddSingleton<ISmsStatusLookup>(_=>new KavenegarSms(CreateSmsClient(),apiKey,"",null));
            services.AddHostedService<SmsReconciliationWorker>();
        }
    }

    private static HttpClient CreateSmsClient()=>new(new SocketsHttpHandler{AllowAutoRedirect=false,UseCookies=false,
        PooledConnectionLifetime=TimeSpan.FromMinutes(5),ConnectTimeout=TimeSpan.FromSeconds(10),
        ActivityHeadersPropagator=null}){Timeout=TimeSpan.FromSeconds(20)};

}
