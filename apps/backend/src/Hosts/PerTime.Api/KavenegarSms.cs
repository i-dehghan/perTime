using System.Net.Http.Headers;
using System.Text.Json;
using PerTime.Identity;
using PerTime.Operations.Postgres;
using System.Globalization;

namespace PerTime.Api;

/// <summary>Adapter for the Kavenegar HTTPS REST API. The provider puts the API key
/// in the path, so never log request URIs, response bodies, destination or message.
/// A transport failure may represent an accepted message and must not be blindly retried.</summary>
public interface IReminderSmsDelivery
{
    Task<long> SendReminderAsync(IranianMobileNumber destination,string message,long localId,CancellationToken ct);
}

public interface ISmsStatusLookup
{
    Task<SmsStatusObservation> LookupAsync(long localId,CancellationToken ct);
}

public sealed class KavenegarSms(HttpClient http, string apiKey, string otpTemplate, string? sender, string otpMode="verify") : IOtpDelivery, IReminderSmsDelivery, ISmsStatusLookup, IDisposable
{
    public void Dispose()=>http.Dispose();
    public async Task SendAsync(IranianMobileNumber destination,string code,CancellationToken ct)
    {
        if(code.Length!=OtpChallenge.CodeLength||!code.All(char.IsAsciiDigit))throw new SmsTransportException("Invalid OTP format.");
        if(otpMode=="verify")
        {
            if(string.IsNullOrWhiteSpace(otpTemplate))throw new SmsTransportException("OTP template required.");
            _=await PostAsync("verify/lookup.json/",new Dictionary<string,string>{
                ["receptor"]=National(destination),["token"]=code,["template"]=otpTemplate,["type"]="sms"
            },ct);
        }
        else if(otpMode=="send")
        {
            var values=new Dictionary<string,string>{["receptor"]=National(destination),["message"]="کد ورود پرتایم: "+code};
            if(!string.IsNullOrWhiteSpace(sender))values["sender"]=sender;
            _=await PostAsync("sms/send.json/",values,ct);
        }
        else throw new SmsTransportException("Invalid OTP delivery mode.");
    }

    // Only an explicitly enabled, durable SMS outbox worker may call this capability.
    public Task<long> SendReminderAsync(IranianMobileNumber destination,string message,long localId,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(sender)||string.IsNullOrWhiteSpace(message)||localId<=0)
            throw new SmsTransportException("SMS sender or operation configuration invalid.");
        return PostAsync("sms/send.json/",new Dictionary<string,string>{
            ["receptor"]=National(destination),["sender"]=sender,["message"]=message,
            ["localid"]=localId.ToString(System.Globalization.CultureInfo.InvariantCulture)
        },ct);
    }

    private static string National(IranianMobileNumber destination)=>"0"+destination.CanonicalValue[3..];

    // Official status-by-local-id endpoint returns localid as a string, with a
    // twelve-hour lookup window. A mismatched/invalid response cannot settle money.
    public Task<SmsStatusObservation> LookupAsync(long localId,CancellationToken ct)
    {
        if(localId<=0)throw new SmsTransportException("Invalid local message identifier.");
        return RequestAsync("sms/statuslocalmessageid.json",new Dictionary<string,string>{
            ["localid"]=localId.ToString(CultureInfo.InvariantCulture)
        },entry=>{
            if(!entry.TryGetProperty("localid",out var returned)||
               (returned.ValueKind==JsonValueKind.String?returned.GetString():returned.GetRawText())!=localId.ToString(CultureInfo.InvariantCulture)||
               !entry.TryGetProperty("status",out var status)||!status.TryGetInt32(out var code)||code is <0 or >1000)
                throw new SmsTransportException("SMS status response invalid.");
            long? providerId=entry.TryGetProperty("messageid",out var provider)&&provider.ValueKind==JsonValueKind.Number&&
                provider.TryGetInt64(out var number)&&number>0?number:null;
            return new SmsStatusObservation(localId,code,providerId);
        },ct);
    }

    private Task<long> PostAsync(string action,Dictionary<string,string> values,CancellationToken ct)=>
        RequestAsync(action,values,entry=>{
            if(!entry.TryGetProperty("messageid",out var messageId)||!messageId.TryGetInt64(out var id)||id<=0)
                throw new SmsTransportException("SMS provider acknowledgement invalid.");
            return id;
        },ct);

    private async Task<T> RequestAsync<T>(string action,Dictionary<string,string> values,Func<JsonElement,T> parse,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(apiKey)||apiKey.Length>256||!apiKey.All(char.IsAsciiLetterOrDigit))throw new SmsTransportException("Kavenegar configuration invalid.");
        using var request=new HttpRequestMessage(HttpMethod.Post,new Uri("https://api.kavenegar.com/v1/"+apiKey+"/"+action));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content=new FormUrlEncodedContent(values);
        try
        {
            using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);
            if(!response.IsSuccessStatusCode)throw new SmsTransportException("SMS provider rejected or failed to acknowledge request.");
            if(response.Content.Headers.ContentLength is >65536)throw new SmsTransportException("SMS provider response too large.");
            await using var stream=await response.Content.ReadAsStreamAsync(ct);
            using var buffer=new MemoryStream();
            var bytes=new byte[4096];
            int count;
            while((count=await stream.ReadAsync(bytes,ct))>0)
            {
                if(buffer.Length+count>65536)throw new SmsTransportException("SMS provider response too large.");
                await buffer.WriteAsync(bytes.AsMemory(0,count),ct);
            }
            buffer.Position=0;using var result=await JsonDocument.ParseAsync(buffer,cancellationToken:ct);
            var root=result.RootElement;
            if(!root.TryGetProperty("return",out var status)||!status.TryGetProperty("status",out var value)||
                !value.TryGetInt32(out var statusCode)||statusCode!=200||!root.TryGetProperty("entries",out var entries))
                throw new SmsTransportException("SMS provider did not acknowledge acceptance.");
            var entry=entries.ValueKind==JsonValueKind.Array&&entries.GetArrayLength()==1?entries[0]:entries;
            if(entry.ValueKind!=JsonValueKind.Object)throw new SmsTransportException("SMS provider acknowledgement invalid.");
            return parse(entry);
        }
        catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}
        catch(HttpRequestException){throw new SmsTransportException("SMS transport outcome unknown.");}
        catch(OperationCanceledException){throw new SmsTransportException("SMS transport timed out; outcome unknown.");}
        catch(JsonException){throw new SmsTransportException("SMS provider acknowledgement invalid.");}
        catch(InvalidOperationException){throw new SmsTransportException("SMS provider acknowledgement invalid.");}
        catch(IOException){throw new SmsTransportException("SMS transport outcome unknown.");}
    }
}

public sealed class SmsTransportException(string message):Exception(message);
