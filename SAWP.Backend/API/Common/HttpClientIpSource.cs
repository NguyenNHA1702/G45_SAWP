using Core.Interfaces;

namespace API.Common;

/// <summary>
/// The address of the visitor of the current request. Behind a trusted proxy, the forwarded-headers middleware
/// (Program.cs, <see cref="Core.Configuration.ReverseProxyOptions"/>) has already replaced the connection address with the visitor's, so
/// this class never reads a forwarded header itself: a header sent by the visitor would be trusted blindly.
/// </summary>
public class HttpClientIpSource : IClientIpSource
{
    private readonly IHttpContextAccessor _accessor;

    public HttpClientIpSource(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    public string? GetClientIp()
    {
        var context = _accessor.HttpContext;
        if (context == null)
        {
            return null;
        }

        var address = context.Connection.RemoteIpAddress;
        if (address == null)
        {
            return null;
        }

        // An IPv4 visitor on an IPv6 socket shows as "::ffff:1.2.3.4"; store and count it as "1.2.3.4"
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }
        return address.ToString();
    }
}
