#if LOCAL_ACCEPTANCE_TEST
using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PerTime.Api;

internal static class PanelProxyChecks
{
    internal static async Task RunAsync()
    {
        static IConfiguration Config(string address) => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["PanelProxy:TrustedProxies:0"] = address }).Build();
        static void Verify(bool value)
        {
            if (!value) throw new InvalidOperationException("Panel proxy trust assertion failed.");
        }
        Verify(PanelProxyTrust.Configure(new ConfigurationBuilder().Build()) is null);
        var options = PanelProxyTrust.Configure(Config("10.23.1.1"))!;
        Verify(options.ForwardedHeaders == ForwardedHeaders.XForwardedFor && options.ForwardLimit == 1 &&
            options.KnownProxies.Count == 1 && options.KnownIPNetworks.Count == 0);
        foreach (var invalid in new[] { "*", "10.0.0.0/8", "0.0.0.0", "::" })
        {
            try { PanelProxyTrust.Configure(Config(invalid)); }
            catch (InvalidOperationException) { continue; }
            throw new InvalidOperationException("An invalid panel proxy address was accepted.");
        }
        var middleware = new ForwardedHeadersMiddleware(_ => Task.CompletedTask, NullLoggerFactory.Instance, Options.Create(options));
        foreach (var trusted in new[] { true, false })
        {
            var ctx = new DefaultHttpContext();
            var peer = trusted ? "10.23.1.1" : "10.23.1.2";
            ctx.Connection.RemoteIpAddress = IPAddress.Parse(peer);
            ctx.Request.Scheme = "https";
            ctx.Request.Host = new HostString("customer.invalid");
            ctx.Request.Headers["X-Forwarded-For"] = "203.0.113.1, 198.51.100.20";
            ctx.Request.Headers["X-Forwarded-Proto"] = "http";
            ctx.Request.Headers["X-Forwarded-Host"] = "other.invalid";
            await middleware.Invoke(ctx);
            // Only the closest forwarded IP from the exact trusted peer, never
            // an arbitrary left-hand spoofed value, and no origin mutation.
            Verify(ctx.Connection.RemoteIpAddress?.ToString() == (trusted ? "198.51.100.20" : peer));
            Verify(ctx.Request.Scheme == "https" && ctx.Request.Host.Host == "customer.invalid");
        }
        Console.WriteLine("Panel proxy exact peer, single hop, invalid input, untrusted peer and preserved HTTPS Host checks passed.");
    }
}
#endif
