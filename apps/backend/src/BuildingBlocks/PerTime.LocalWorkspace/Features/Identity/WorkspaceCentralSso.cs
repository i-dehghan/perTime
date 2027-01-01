#if LOCAL_ACCEPTANCE
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authentication;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PerTime.Api;

// Isolated SQLite acceptance only. Credentials and bindings are supplied by the
// operator; the central subject is never inferred from a phone number or name.
internal sealed class WorkspaceCentralSso : ILocalRealtimeSessionValidator
{
    internal const string Scheme = "PerTimeImbria";
    internal const string BindingClaim = "pertime.central.binding";
    internal const string CallbackPath = "/api/v1/identity/sso/callback";
    private readonly string issuer, origin, client, secret, organization;
    private readonly Dictionary<(string Subject,string Role),string> bindings;
    private readonly HttpClient http;
    private readonly ConcurrentDictionary<string, Session> sessions = new();
    private readonly object gate = new();
    private sealed record Session(string Subject,string Role,string Account,string Access,DateTimeOffset Expires);

    internal WorkspaceCentralSso(IConfiguration configuration)
    {
        string Required(string key) => configuration["LocalSso:"+key] is {Length:>0} v ? v : throw new InvalidOperationException("Missing LocalSso:"+key);
        static Uri Local(string input,bool secure)
        {
            if(!Uri.TryCreate(input,UriKind.Absolute,out var uri) || !uri.IsLoopback || uri.UserInfo!="" || uri.Query!="" || uri.Fragment!="" ||
                (secure ? uri.Scheme!="https" : uri.Scheme is not ("https" or "http"))) throw new InvalidOperationException("SSO acceptance requires trusted loopback endpoints.");
            return uri;
        }
        var authority=Local(Required("Issuer"),false);
        if(authority.AbsolutePath!="/oidc") throw new InvalidOperationException("Expected Imbria OIDC issuer.");
        issuer=authority.AbsoluteUri.TrimEnd('/');
        var product=Local(Required("Origin"),true);
        if(product.AbsolutePath!="/") throw new InvalidOperationException("Invalid product origin.");
        origin=product.GetLeftPart(UriPartial.Authority);
        client=Required("ClientId"); secret=Required("ClientSecret"); organization=Required("OrganizationId");
        if(!Guid.TryParseExact(organization,"D",out _) || !System.Text.RegularExpressions.Regex.IsMatch(client,"^[a-z][a-z0-9-]{2,63}$"))
            throw new InvalidOperationException("Invalid Imbria client or tenant.");
        bindings=new();
        foreach(var b in configuration.GetSection("LocalSso:Bindings").GetChildren())
        {
            var subject=b["Subject"]; var role=b["Role"]; var mobile=b["FixtureMobile"];
            if(!Guid.TryParseExact(subject,"D",out _) || role is not ("customer" or "provider" or "admin") ||
                mobile is null || !System.Text.RegularExpressions.Regex.IsMatch(mobile,role switch {
                    "admin"=>"^\\+989000009999$", "customer"=>"^\\+98900000100[1-4]$", _=>"^\\+98900000200[1-9]$"}) ||
                !bindings.TryAdd((subject!,role),mobile))
                throw new InvalidOperationException("Invalid or duplicate explicit SSO fixture binding.");
        }
        if(bindings.Count==0 || bindings.Count>30 || bindings.GroupBy(x=>(x.Key.Role,x.Value)).Any(g=>g.Count()!=1))
            throw new InvalidOperationException("SSO requires unique bounded fixture bindings.");
        http=new HttpClient(new IssuerHandler(authority){AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(8)};
    }

    private TokenValidationParameters Validation() => new()
    {
        ValidateIssuer=true, ValidIssuer=issuer, ValidateAudience=true, ValidAudience=client,
        ValidateIssuerSigningKey=true, RequireSignedTokens=true, RequireExpirationTime=true,
        ValidateLifetime=true, ClockSkew=TimeSpan.Zero, ValidAlgorithms=[SecurityAlgorithms.RsaSha256]
    };
    internal void Configure(OpenIdConnectOptions o)
    {
        o.Authority=issuer; o.RequireHttpsMetadata=new Uri(issuer).Scheme=="https";
        o.Backchannel=http; o.ClientId=client; o.ClientSecret=secret; o.CallbackPath=CallbackPath;
        o.SignInScheme=WorkspaceIdentity.Scheme("invalid"); // ticket is handled explicitly below, never issued to this scheme
        o.ResponseType=OpenIdConnectResponseType.Code; o.ResponseMode=OpenIdConnectResponseMode.Query;
        o.UsePkce=true; o.SaveTokens=true; o.MapInboundClaims=false;
        o.Scope.Clear(); o.Scope.Add("openid"); o.Scope.Add("profile");
        o.RemoteAuthenticationTimeout=TimeSpan.FromMinutes(5);
        o.CorrelationCookie.SameSite=o.NonceCookie.SameSite=SameSiteMode.Lax;
        o.CorrelationCookie.SecurePolicy=o.NonceCookie.SecurePolicy=CookieSecurePolicy.Always;
        o.TokenValidationParameters=Validation();
        o.Events.OnRedirectToIdentityProvider=c=>{
            if(!IssuerHandler.Trusted(new Uri(issuer),new Uri(c.ProtocolMessage.IssuerAddress))) throw new SecurityTokenException("Untrusted authorization endpoint.");
            c.ProtocolMessage.RedirectUri=origin+CallbackPath;
            return Task.CompletedTask;
        };
        o.Events.OnAuthorizationCodeReceived=async c=>{
            var config=await o.ConfigurationManager!.GetConfigurationAsync(c.HttpContext.RequestAborted);
            if(config.Issuer!=issuer) throw new SecurityTokenException("Issuer mismatch.");
            using var request=new HttpRequestMessage(HttpMethod.Post,config.TokenEndpoint);
            request.Headers.Authorization=new AuthenticationHeaderValue("Basic",Convert.ToBase64String(Encoding.UTF8.GetBytes(Uri.EscapeDataString(client)+":"+Uri.EscapeDataString(secret))));
            request.Content=new FormUrlEncodedContent(c.TokenEndpointRequest!.Parameters.Where(x=>x.Key is not ("client_secret" or "client_id")));
            using var response=await http.SendAsync(request,c.HttpContext.RequestAborted);
            response.EnsureSuccessStatusCode();
            c.HandleCodeRedemption(new OpenIdConnectMessage(await response.Content.ReadAsStringAsync(c.HttpContext.RequestAborted)));
        };
        o.Events.OnTokenValidated=async c=>{
            var config=await o.ConfigurationManager!.GetConfigurationAsync(c.HttpContext.RequestAborted);
            if(config.Issuer!=issuer) throw new SecurityTokenException("Issuer mismatch.");
            var validation=Validation(); validation.IssuerSigningKeys=config.SigningKeys;
            if(!(await new JsonWebTokenHandler().ValidateTokenAsync(c.SecurityToken.RawData,validation)).IsValid)
                throw new SecurityTokenException("Invalid identity signature.");
            c.Properties!.Items["central-exp"]=new DateTimeOffset(c.SecurityToken.ValidTo).ToUnixTimeSeconds().ToString();
        };
        o.Events.OnTicketReceived=async c=>{
            var ctx=c.HttpContext; var ct=ctx.RequestAborted;
            var subject=c.Principal?.FindFirst("sub")?.Value;
            c.Properties!.Items.TryGetValue("panel",out var role);
            var access=c.Properties.GetTokenValue("access_token");
            if(subject is null || role is null || access is null || !bindings.TryGetValue((subject,role),out var mobile))
                { c.HandleResponse(); ctx.Response.Redirect("/#/"+
                    (role is "admin" or "customer" or "provider"?role:"customer")+"/login?sso=denied"); return; }
            var accessExpiry=await ProfileExpiry(access,subject,role,ct);
            if(accessExpiry is null || !c.Properties.Items.TryGetValue("central-exp",out var expText) || !long.TryParse(expText,out var end))
                throw new SecurityTokenException("Unverified product context.");
            var expires=new[]{DateTimeOffset.FromUnixTimeSeconds(end),accessExpiry.Value,DateTimeOffset.UtcNow.AddMinutes(3)}.Min();
            if(expires<=DateTimeOffset.UtcNow) throw new SecurityTokenException("Expired identity.");
            var db=ctx.RequestServices.GetRequiredService<WorkspaceDb>();
            var account=await db.Database.SqlQuery<WorkspaceIdentity.AccountRow>($"SELECT Id,Mobile,DisplayName FROM LocalAcceptanceAccounts WHERE Mobile={mobile}").SingleOrDefaultAsync(ct);
            if(account is null || (role=="provider" && !await db.Database.SqlQuery<int>($"SELECT 1 AS Value FROM DemoBusinesses WHERE Owner={account.Id} LIMIT 1").AnyAsync(ct)))
                throw new SecurityTokenException("Unbound test account.");
            var id=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            lock(gate)
            {
                foreach(var entry in sessions.Where(x=>x.Value.Expires<=DateTimeOffset.UtcNow).ToArray()) sessions.TryRemove(entry.Key,out _);
                if(sessions.Count>=1000) throw new InvalidOperationException("SSO session capacity reached.");
                sessions.TryAdd(id,new(subject,role,account.Id,access,expires));
            }
            var old=await ctx.AuthenticateAsync(WorkspaceIdentity.Scheme(role));
            if(old.Principal is not null) Remove(old.Principal);
            ctx.RequestServices.GetRequiredService<BookingRealtimeBus>().CloseLocal(ctx.Request.Cookies[WorkspaceIdentity.CookieName(role)]);
            var principal=new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier,account.Id), new Claim(ClaimTypes.Role,role),
                new Claim(ClaimTypes.Name,account.DisplayName),new Claim("pertime.local.mobile","0"+account.Mobile[3..]),
                new Claim(BindingClaim,id)],WorkspaceIdentity.Scheme(role)));
            await ctx.SignInAsync(WorkspaceIdentity.Scheme(role),principal,new AuthenticationProperties{ExpiresUtc=expires,IsPersistent=false,AllowRefresh=false});
            c.HandleResponse();
            ctx.Response.Redirect(role=="admin"?"/#/admin":"/#/"+role+"/home");
        };
        o.Events.OnRemoteFailure=c=>{c.HandleResponse(); c.Response.StatusCode=401;return c.Response.WriteAsync("Central sign-in could not be verified.");};
    }
    private async Task<DateTimeOffset?> ProfileExpiry(string token,string subject,string role,CancellationToken ct)
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,new Uri(new Uri(issuer),"/api/v1/profile"));
        request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
        using var response=await http.SendAsync(request,ct);
        if(!response.IsSuccessStatusCode)return null;
        var p=await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken:ct);
        if(p.GetProperty("issuer").GetString()!=issuer || p.GetProperty("application").GetString()!=client ||
            p.GetProperty("organizationId").GetString()!=organization || p.GetProperty("subject").GetString()!=subject ||
            p.GetProperty("authorizationMode").GetString()!="centralized" ||
            !p.GetProperty("permissions").EnumerateArray().Any(v=>v.GetString()=="pertime."+role) ||
            p.GetProperty("planEntitlements").GetProperty("status").GetString() is not ("not_required" or "active")) return null;
        var expires=DateTimeOffset.FromUnixTimeSeconds(p.GetProperty("tokenExpiresAt").GetInt64());
        return expires>DateTimeOffset.UtcNow?expires:null;
    }
    public async Task<bool> IsValid(ClaimsPrincipal principal,CancellationToken ct)
    {
        var key=principal.FindFirstValue(BindingClaim);
        if(key is null || !sessions.TryGetValue(key,out var s) || s.Expires<=DateTimeOffset.UtcNow ||
            s.Role!=principal.FindFirstValue(ClaimTypes.Role) || s.Account!=principal.FindFirstValue(ClaimTypes.NameIdentifier)) return false;
        try { if(await ProfileExpiry(s.Access,s.Subject,s.Role,ct) is not null && sessions.ContainsKey(key))return true; }
        catch(Exception) when(!ct.IsCancellationRequested) { }
        sessions.TryRemove(key,out _); return false;
    }
    internal void Remove(ClaimsPrincipal principal)
    { if(principal.FindFirstValue(BindingClaim) is { } id)sessions.TryRemove(id,out _); }

    internal void Map(RouteGroupBuilder group)
    {
        group.MapGet("/sso/start/{role}",(string role,HttpContext ctx)=>{
            if(role is not ("admin" or "customer" or "provider") || !ctx.Request.IsHttps ||
                "https://"+ctx.Request.Host.Value!=origin ||
                (ctx.Request.Headers.TryGetValue("Sec-Fetch-Site",out var site) && site.ToString()!="same-origin" && site.ToString()!="none")) return Results.StatusCode(403);
            var props=new AuthenticationProperties{RedirectUri="/#/"+role+"/login"}; props.Items["panel"]=role;
            return Results.Challenge(props,[Scheme]);
        });
    }
    private sealed class IssuerHandler(Uri issuer):HttpClientHandler
    {
        internal static bool Trusted(Uri expected,Uri actual)=>expected.Scheme==actual.Scheme && expected.Authority==actual.Authority && actual.UserInfo=="";
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)=>
            request.RequestUri is { } uri && Trusted(issuer,uri) ? base.SendAsync(request,ct) : throw new SecurityTokenException("Untrusted Imbria endpoint.");
    }
}
#endif
