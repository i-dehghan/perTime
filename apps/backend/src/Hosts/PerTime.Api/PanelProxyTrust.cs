using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace PerTime.Api;

/// <summary>Optional source address forwarding for the three deployment edges.
/// HTTPS and the actual public Host stay on the original request.</summary>
internal static class PanelProxyTrust
{
    internal static ForwardedHeadersOptions? Configure(IConfiguration configuration)
    {
        var addresses = configuration.GetSection("PanelProxy:TrustedProxies").GetChildren()
            .Select(child => child.Value).ToArray();
        if (addresses.Length == 0) return null;
        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor,
            ForwardLimit = 1
        };
        // Do not trust all private IPs, all loopback, or operator-supplied CIDRs.
        // Each configured address must be the exact observed central API peer.
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        foreach (var address in addresses)
        {
            if (!IPAddress.TryParse(address, out var ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
                throw new InvalidOperationException("PanelProxy:TrustedProxies must contain explicit proxy IP addresses.");
            options.KnownProxies.Add(ip);
        }
        return options;
    }
}
