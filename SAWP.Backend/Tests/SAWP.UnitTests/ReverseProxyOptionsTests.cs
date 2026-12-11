using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Core.Configuration;
using FluentAssertions;
using Xunit;

namespace SAWP.UnitTests;

/// <summary>
/// OVR-33: only trusted proxies may pass on the visitor's address. The trusted address ranges come from the settings
/// (ReverseProxy:CloudflareNetworks in appsettings.json, ReverseProxy:TrustedNetworks); a wrong range stops the start.
/// </summary>
public class ReverseProxyOptionsTests
{
    [Fact]
    public void OVR33_GetTrustedRanges_CloudflareOff_UsesOnlyTheTrustedNetworks()
    {
        var options = new ReverseProxyOptions
        {
            TrustCloudflare = false,
            CloudflareNetworks = new List<string> { "104.16.0.0/13" },
            TrustedNetworks = new List<string> { "10.0.0.5/32" },
        };

        List<IPNetwork> ranges = options.GetTrustedRanges();

        ranges.Should().HaveCount(1);
        ranges[0].BaseAddress.Should().Be(IPAddress.Parse("10.0.0.5"));
        ranges[0].PrefixLength.Should().Be(32);
    }

    [Fact]
    public void OVR33_GetTrustedRanges_CloudflareOn_ReadsIPv4AndIPv6RangesThenTheTrustedNetworks()
    {
        var options = new ReverseProxyOptions
        {
            TrustCloudflare = true,
            CloudflareNetworks = new List<string> { "104.16.0.0/13", "2400:cb00::/32" },
            TrustedNetworks = new List<string> { "192.168.1.10/32" },
        };

        List<IPNetwork> ranges = options.GetTrustedRanges();

        ranges.Should().HaveCount(3);
        ranges[0].BaseAddress.Should().Be(IPAddress.Parse("104.16.0.0"));
        ranges[0].PrefixLength.Should().Be(13);
        ranges[1].BaseAddress.Should().Be(IPAddress.Parse("2400:cb00::"));
        ranges[1].PrefixLength.Should().Be(32);
        ranges[2].BaseAddress.Should().Be(IPAddress.Parse("192.168.1.10"));
    }

    [Fact]
    public void OVR33_GetTrustedRanges_CloudflareOnWithAnEmptyList_StopsTheStart()
    {
        var options = new ReverseProxyOptions { TrustCloudflare = true };

        Action read = () => options.GetTrustedRanges();

        read.Should().Throw<InvalidOperationException>()
            .WithMessage("*ReverseProxy:TrustCloudflare is true, but ReverseProxy:CloudflareNetworks is empty*");
    }

    [Fact]
    public void OVR33_GetTrustedRanges_SpacesAroundARange_AreIgnored()
    {
        var options = new ReverseProxyOptions { TrustedNetworks = new List<string> { " 10.0.0.0/8 " } };

        List<IPNetwork> ranges = options.GetTrustedRanges();

        ranges.Should().HaveCount(1);
        ranges[0].BaseAddress.Should().Be(IPAddress.Parse("10.0.0.0"));
        ranges[0].PrefixLength.Should().Be(8);
    }

    [Theory]
    [InlineData("10.0.0.5")]          // no prefix length
    [InlineData("10.0.0.0/33")]       // longer than an IPv4 address
    [InlineData("10.0.0.5/8")]        // not the first address of its range
    [InlineData("2400:cb00::1/32")]   // not the first address of its range (IPv6)
    [InlineData("sawp.example/24")]   // a host name, not an address
    [InlineData("")]                  // empty entry, e.g. ReverseProxy__TrustedNetworks__0=
    public void OVR33_GetTrustedRanges_WrongTrustedNetwork_StopsTheStartAndNamesTheSetting(string range)
    {
        var options = new ReverseProxyOptions { TrustedNetworks = new List<string> { range } };

        Action read = () => options.GetTrustedRanges();

        read.Should().Throw<InvalidOperationException>()
            .WithMessage($"ReverseProxy:TrustedNetworks: '{range}' is not an address range*");
    }

    [Fact]
    public void OVR33_GetTrustedRanges_WrongCloudflareRange_NamesTheCloudflareSetting()
    {
        var options = new ReverseProxyOptions
        {
            TrustCloudflare = true,
            CloudflareNetworks = new List<string> { "104.16.0.5/13" },
        };

        Action read = () => options.GetTrustedRanges();

        read.Should().Throw<InvalidOperationException>()
            .WithMessage("ReverseProxy:CloudflareNetworks: '104.16.0.5/13' is not an address range*");
    }

    [Fact]
    public void OVR33_ShippedAppSettings_CloudflareListIsValidAndOffByDefault()
    {
        string settingsPath = FindApiAppSettings();
        using JsonDocument settings = JsonDocument.Parse(File.ReadAllText(settingsPath));
        JsonElement section = settings.RootElement.GetProperty(ReverseProxyOptions.SectionName);

        var cloudflareNetworks = new List<string>();
        foreach (JsonElement entry in section.GetProperty("CloudflareNetworks").EnumerateArray())
        {
            cloudflareNetworks.Add(entry.GetString() ?? string.Empty);
        }

        section.GetProperty("TrustCloudflare").GetBoolean().Should().BeFalse("only a server behind Cloudflare turns it on");

        var options = new ReverseProxyOptions { TrustCloudflare = true, CloudflareNetworks = cloudflareNetworks };
        List<IPNetwork> ranges = options.GetTrustedRanges();

        ranges.Should().HaveCount(cloudflareNetworks.Count).And.NotBeEmpty();
        ranges.Should().Contain(range => range.BaseAddress.AddressFamily == AddressFamily.InterNetwork,
            "Cloudflare connects over IPv4");
        ranges.Should().Contain(range => range.BaseAddress.AddressFamily == AddressFamily.InterNetworkV6,
            "Cloudflare connects over IPv6");
    }

    /// <summary>
    /// The API's appsettings.json in the source tree: the test runs from Tests/SAWP.UnitTests/bin/..., so this looks
    /// in each parent folder for API/appsettings.json.
    /// </summary>
    private static string FindApiAppSettings()
    {
        DirectoryInfo? folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null)
        {
            string candidate = Path.Combine(folder.FullName, "API", "appsettings.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }
            folder = folder.Parent;
        }

        throw new FileNotFoundException("API/appsettings.json was not found above " + AppContext.BaseDirectory);
    }
}
