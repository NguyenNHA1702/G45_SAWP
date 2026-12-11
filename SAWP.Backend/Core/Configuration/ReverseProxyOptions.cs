using System.Net;

namespace Core.Configuration;

/// <summary>
/// Which proxies in front of the API may tell it the visitor's address and the scheme (https) through forwarded
/// headers (section "ReverseProxy" of the settings). A header from any other address is ignored, so a visitor cannot
/// pretend to come from somewhere else (that would dodge the per-client limit of OVR-33 and put a false address in the
/// audit log).
/// </summary>
public class ReverseProxyOptions
{
    public const string SectionName = "ReverseProxy";

    /// <summary>The header in which Cloudflare passes the visitor's address.</summary>
    public const string CloudflareClientAddressHeader = "CF-Connecting-IP";

    /// <summary>
    /// True when the API sits behind the Cloudflare proxy: the ranges in <see cref="CloudflareNetworks"/> are trusted,
    /// and the visitor's address is read from the <see cref="CloudflareClientAddressHeader"/> header.
    /// </summary>
    public bool TrustCloudflare { get; set; }

    /// <summary>
    /// The address ranges Cloudflare connects from, in CIDR form. The list ships in appsettings.json, copied from
    /// https://www.cloudflare.com/ips/; when Cloudflare changes its ranges, change the list there (no rebuild needed).
    /// Used only when <see cref="TrustCloudflare"/> is true.
    /// </summary>
    public List<string> CloudflareNetworks { get; set; } = new();

    /// <summary>Other proxies to trust, as address ranges in CIDR form, e.g. "10.0.0.0/8" or "192.168.1.10/32".</summary>
    public List<string> TrustedNetworks { get; set; } = new();

    /// <summary>
    /// Every address range to trust: the Cloudflare ranges (only when <see cref="TrustCloudflare"/> is true), then
    /// <see cref="TrustedNetworks"/>. Throws, with a message that names the setting, when a range is not a valid
    /// address range or when Cloudflare is trusted but its list is empty; Program.cs calls this at start-up, so a
    /// wrong setting stops the start.
    /// </summary>
    public List<IPNetwork> GetTrustedRanges()
    {
        var ranges = new List<IPNetwork>();

        if (TrustCloudflare)
        {
            if (CloudflareNetworks.Count == 0)
            {
                throw new InvalidOperationException(
                    $"{SectionName}:TrustCloudflare is true, but {SectionName}:CloudflareNetworks is empty. " +
                    "List Cloudflare's address ranges from https://www.cloudflare.com/ips/ in appsettings.json.");
            }

            foreach (string range in CloudflareNetworks)
            {
                ranges.Add(ParseRange(range, nameof(CloudflareNetworks)));
            }
        }

        foreach (string range in TrustedNetworks)
        {
            ranges.Add(ParseRange(range, nameof(TrustedNetworks)));
        }

        return ranges;
    }

    /// <summary>
    /// Reads one address range such as "103.21.244.0/22" or "2400:cb00::/32" (spaces around it are ignored).
    /// Refused: no prefix length ("10.0.0.5"), a length too long for the address ("10.0.0.0/33"), and an address that
    /// is not the first one of its range ("10.0.0.5/8"): that is usually a typing mistake, and reading it as the whole
    /// of 10.0.0.0/8 would trust far more proxies than meant.
    /// </summary>
    private static IPNetwork ParseRange(string? range, string settingName)
    {
        string text = range == null ? string.Empty : range.Trim();

        // The .NET parser checks the address and the prefix length
        bool isRange = IPNetwork.TryParse(text, out IPNetwork network);

        // .NET 8 refuses an address that is not the first of its range, but newer .NET versions quietly round it down,
        // so this is checked here as well: the address typed before the slash must be the range's first address
        bool addressIsFirstOfRange = false;
        if (isRange)
        {
            int slashPosition = text.IndexOf('/');
            string typedAddress = text.Substring(0, slashPosition);
            addressIsFirstOfRange = IPAddress.TryParse(typedAddress, out IPAddress? address)
                                    && address.Equals(network.BaseAddress);
        }

        if (!isRange || !addressIsFirstOfRange)
        {
            throw new InvalidOperationException(
                $"{SectionName}:{settingName}: '{range}' is not an address range such as 10.0.0.0/8 or 192.168.1.10/32.");
        }

        return network;
    }
}
