using Core.Configuration;
using Microsoft.AspNetCore.HttpOverrides;

namespace API.Common;

/// <summary>Turns the <see cref="ReverseProxyOptions"/> into the settings of the forwarded-headers middleware.</summary>
public static class ForwardedHeadersSetup
{
    /// <param name="options">The middleware settings to fill in.</param>
    /// <param name="trustCloudflare">True behind the Cloudflare proxy (ReverseProxy:TrustCloudflare).</param>
    /// <param name="trustedRanges">The checked ranges from <see cref="ReverseProxyOptions.GetTrustedRanges"/>.</param>
    public static void Apply(
        ForwardedHeadersOptions options,
        bool trustCloudflare,
        List<System.Net.IPNetwork> trustedRanges)
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

        if (trustCloudflare)
        {
            options.ForwardedForHeaderName = ReverseProxyOptions.CloudflareClientAddressHeader;
        }

        // The ASP.NET Core 8 middleware has its own address range type, so each checked range is copied into it
        foreach (System.Net.IPNetwork range in trustedRanges)
        {
            var middlewareRange = new Microsoft.AspNetCore.HttpOverrides.IPNetwork(range.BaseAddress, range.PrefixLength);
            options.KnownNetworks.Add(middlewareRange);
        }
    }
}
