using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PerTime.Api;

internal static class LocalSmsSettings
{
    internal static void Load(WebApplicationBuilder builder)
    {
        if (!builder.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("LocalAcceptance:TestOtpEnabled")) return;
        // The shared file lives alongside PerTime.slnx; feature launch paths may
        // start in the API project rather than the repository root.
        for (var dir=new DirectoryInfo(builder.Environment.ContentRootPath);dir is not null;dir=dir.Parent)
        {
            if(!File.Exists(Path.Combine(dir.FullName,"PerTime.slnx")))continue;
            var path=Path.Combine(dir.FullName,".pertime-sms.local.json");
            if(!File.Exists(path))return;
            try
            {
                using var document=JsonDocument.Parse(File.ReadAllText(path));
                var otp=document.RootElement.GetProperty("otp");
                if(!otp.GetProperty("enabled").GetBoolean())return;
                string Get(string name)=>otp.TryGetProperty(name,out var value)?value.GetString()??"":"";
                var signingKey=Get("signingKey");
                if(signingKey.Length<64)throw new InvalidOperationException();
                builder.Configuration["Kavenegar:OtpEnabled"]="true";
                builder.Configuration["Kavenegar:ApiKey"]=Get("apiKey");
                builder.Configuration["Kavenegar:OtpMode"]=Get("mode") is {Length:>0} mode?mode:"send";
                builder.Configuration["Kavenegar:OtpTemplate"]=Get("template");
                builder.Configuration["Kavenegar:Sender"]=Get("sender");
                builder.Configuration["Identity:OtpKey"]=Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(signingKey)));
                return;
            }
            catch(Exception error) when(error is IOException or JsonException or InvalidOperationException or KeyNotFoundException or UnauthorizedAccessException)
            {throw new InvalidOperationException("Invalid private local OTP configuration.");}
        }
    }

    internal static void Validate(IConfiguration configuration)
    {
        var key=configuration["Kavenegar:ApiKey"];
        var template=configuration["Kavenegar:OtpTemplate"]??"";
        var mode=configuration["Kavenegar:OtpMode"]??(template.Length>0?"verify":"send");
        var sender=configuration["Kavenegar:Sender"];
        if(string.IsNullOrWhiteSpace(key)||key.Length>256||!key.All(char.IsAsciiLetterOrDigit)||
           mode is not ("send" or "verify")||
           (mode=="verify"&&(template.Length is <1 or >100||!template.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_')))||
           (!string.IsNullOrEmpty(sender)&&(sender.Length is <3 or >30||!sender.All(char.IsAsciiDigit))))
            throw new InvalidOperationException("Kavenegar OTP settings are incomplete.");
    }

    internal static KavenegarSms CreateDelivery(IConfiguration configuration)
    {
        Validate(configuration);
        var key=configuration["Kavenegar:ApiKey"]!;
        var template=configuration["Kavenegar:OtpTemplate"]??"";
        var mode=configuration["Kavenegar:OtpMode"]??(template.Length>0?"verify":"send");
        var client=new HttpClient(new SocketsHttpHandler{AllowAutoRedirect=false,UseCookies=false,
            PooledConnectionLifetime=TimeSpan.FromMinutes(5),ConnectTimeout=TimeSpan.FromSeconds(10),
            ActivityHeadersPropagator=null}){Timeout=TimeSpan.FromSeconds(20)};
        return new KavenegarSms(client,key,template,configuration["Kavenegar:Sender"],mode);
    }
}
