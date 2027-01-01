using PerTime.Operations;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;
using Microsoft.AspNetCore.Authentication;

namespace PerTime.Api;

// Optional adapter for a centrally authenticated isolated workspace.
public interface ILocalRealtimeSessionValidator
{
    Task<bool> IsValid(ClaimsPrincipal principal,CancellationToken ct);
}


/// <summary>Ephemeral, bounded invalidation fanout. Durable booking/membership rows and notices are
/// the source of truth; clients fetch them over their ordinary authorized endpoints.</summary>
public sealed class BookingRealtimeBus : IBookingChangePublisher
{
    private readonly object gate=new();
    private readonly Dictionary<Guid,Subscription> subscriptions=[];
    internal sealed class Subscription(BookingRealtimeBus owner, string role,string account,string? localSession):IDisposable
    {
        internal readonly Guid Id=Guid.NewGuid();
        internal string Role { get; }=role;
        internal string Account { get; }=account;
        internal string? LocalSession { get; }=localSession;
        internal volatile bool Closed;
        internal int PendingKinds;
        internal Channel<byte> Signals { get; }=Channel.CreateBounded<byte>(new BoundedChannelOptions(1){
            FullMode=BoundedChannelFullMode.DropWrite,SingleReader=true,SingleWriter=false});
        public void Dispose()=>owner.Remove(this);
    }

    internal Subscription? Subscribe(string role,string account,string? localSession)
    {
        lock(gate)
        {
            // Fixed bounds prevent a signed-in client from allocating unlimited connections.
            if(subscriptions.Count>=1024||subscriptions.Values.Count(s=>s.Role==role&&s.Account==account)>=8)return null;
            var subscription=new Subscription(this,role,account,localSession);
            subscriptions.Add(subscription.Id,subscription);
            return subscription;
        }
    }

    private void Remove(Subscription subscription)
    {
        lock(gate)
        {
            subscription.Closed=true;
            subscriptions.Remove(subscription.Id);
            subscription.Signals.Writer.TryComplete();
        }
    }

    // Only an authoritative booking or membership mutation may call this, after its database commit.
    // The channel carries no booking, tenant, account, phone, name or other data.
    public void Publish(BookingChange change) => Publish(change.Customer.ToString(),change.Provider.ToString());

    public void Publish(string customer,string? provider)=>Signal(customer,provider,1);
    public void PublishMembership(string customer,string? provider)=>Signal(customer,provider,2);

    private void Signal(string customer,string? provider,byte eventKind)
    {
        lock(gate)
            foreach(var s in subscriptions.Values)
                if(s.Role=="customer"&&s.Account==customer||s.Role=="provider"&&s.Account==provider)
                {
                    // Preserve both kinds when a bounded wake is already queued.
                    // A mixed batch becomes sync, which reloads all authorized read models.
                    Interlocked.Or(ref s.PendingKinds,eventKind);
                    s.Signals.Writer.TryWrite(1);
                }
    }

    internal static string? LocalSessionKey(string? cookie) => string.IsNullOrEmpty(cookie)?null:
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(cookie)));

    internal void CloseLocal(string? cookie)
    {
        var key=LocalSessionKey(cookie);
        if(key is null)return;
        lock(gate)
            foreach(var sub in subscriptions.Values.Where(s=>s.LocalSession==key).ToArray())
                Remove(sub);
    }
}

public static class BookingRealtimeEndpoints
{
    private static readonly byte[] Changed="booking.changed"u8.ToArray();
    private static readonly byte[] MembershipChanged="membership.changed"u8.ToArray();
    private static readonly byte[] Sync="sync"u8.ToArray();

    public static void MapBookingRealtime(this WebApplication app, bool localAcceptance=false)
    {
        foreach(var role in new[]{"customer","provider"})
            app.MapMethods($"/api/v1/realtime/{role}", ["GET","CONNECT"], (HttpContext http) => Run(http,role,localAcceptance))
                .RequireAuthorization(policy=>policy.RequireRole(role)).ExcludeFromDescription();
    }

    private static bool SameOrigin(HttpRequest request)
    {
        if(!request.IsHttps || request.Headers.Origin.Count!=1 ||
           !Uri.TryCreate(request.Headers.Origin.ToString(),UriKind.Absolute,out var origin)||
           !Uri.TryCreate("https://"+request.Host.Value,UriKind.Absolute,out var expected))
            return false;
        return origin.Scheme=="https"&&origin.AbsolutePath=="/"&&origin.Query==""&&origin.Fragment==""&&origin.UserInfo==""&&
            string.Equals(origin.IdnHost,expected.IdnHost,StringComparison.OrdinalIgnoreCase)&&origin.Port==expected.Port;
    }

    private static async Task Run(HttpContext http,string role,bool local)
    {
        // WebSocket browsers cannot attach custom X-PerTime headers. The fixed path
        // selects the role's host-only cookie; the validated principal must match.
        http.Response.Headers.CacheControl="no-store";
        if(!SameOrigin(http.Request)||!http.WebSockets.IsWebSocketRequest||
           http.User.FindFirstValue(ClaimTypes.Role)!=role||
           http.User.FindFirstValue(ClaimTypes.NameIdentifier) is not {Length:>0} account)
        {
            http.Response.StatusCode=403;return;
        }

        var token=http.Features.Get<AccountAuthentication.SessionCookie>()?.Value;
        var localCookie=local?http.Request.Cookies["__Host-pertime-local-"+role]:null;
        var localExpiry=local?(await http.AuthenticateAsync()).Properties?.ExpiresUtc:null;
        if(local?string.IsNullOrEmpty(localCookie)||localExpiry is null:token is null)
        {
            http.Response.StatusCode=403;return;
        }
        var bus=http.RequestServices.GetRequiredService<BookingRealtimeBus>();
        using var sub=bus.Subscribe(role,account,BookingRealtimeBus.LocalSessionKey(localCookie));
        if(sub is null){http.Response.StatusCode=429;return;}
        using var socket=await http.WebSockets.AcceptWebSocketAsync();
        using var stop=CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted);
        var receiving=WatchClient(socket,stop);
        try
        {
            // Revalidate the PG session before every send (including periodic sync).
            // Local acceptance deliberately uses an absolute cookie lifetime; logout
            // additionally closes just this cookie's subscriptions.
            async Task<bool> IsValid()
            {
                if(local)return !sub.Closed&&localExpiry>DateTimeOffset.UtcNow &&
                    (http.RequestServices.GetService<ILocalRealtimeSessionValidator>() is not { } validator || await validator.IsValid(http.User,stop.Token));
                await using var scope=http.RequestServices.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
                var sessions=scope.ServiceProvider.GetRequiredService<IAccountSessions>();
                var current=await sessions.ValidateAsync(token,stop.Token);
                return current is not null&&current.AccountId.ToString()==account&&current.Role==role;
            }

            while(!stop.IsCancellationRequested&&!sub.Closed)
            {
                using var wait=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                wait.CancelAfter(TimeSpan.FromSeconds(25));
                var changed=0;
                try
                {
                    if(!await sub.Signals.Reader.WaitToReadAsync(wait.Token))break;
                    while(sub.Signals.Reader.TryRead(out _)){}
                    changed=Interlocked.Exchange(ref sub.PendingKinds,0);
                }
                catch(OperationCanceledException) when(!stop.IsCancellationRequested){ }
                if(stop.IsCancellationRequested||sub.Closed||!await IsValid()||sub.Closed)break;
                // Periodic sync repairs missed hints after a process restart or a
                // different backend instance; it is not an authoritative event.
                using var sending=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                sending.CancelAfter(TimeSpan.FromSeconds(5));
                await socket.SendAsync((changed==1?Changed:changed==2?MembershipChanged:Sync).AsMemory(),WebSocketMessageType.Text,true,sending.Token);
            }
        }
        catch(OperationCanceledException){ }
        catch(WebSocketException){ }
        catch(Exception)
        {
            // A failed validation/query must close the channel, never leak a token
            // or send an event using stale authorization.
            http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("BookingRealtime")
                .LogWarning("Booking realtime connection closed after validation failure.");
        }
        finally
        {
            stop.Cancel();
            // Cancelled receive may abort the socket. Either way the client reconnects
            // and reloads the committed read model. No user payload is accepted.
            try{await receiving;}catch(OperationCanceledException){}catch(WebSocketException){}
            socket.Abort();
        }
    }

    private static async Task WatchClient(WebSocket socket,CancellationTokenSource stop)
    {
        try
        {
            // This channel is send-only: any application message is a protocol violation.
            _=await socket.ReceiveAsync(new ArraySegment<byte>(new byte[128]),stop.Token);
        }
        catch(OperationCanceledException){}
        catch(WebSocketException){}
        finally{stop.Cancel();}
    }
}
