using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace Chandanala.ERP.Web.Auth;

public static class CloudSecurityConfig
{
    public const string KnownProxiesConfigKey = "ForwardedHeaders:KnownProxies";
    public const string KnownIPNetworksConfigKey = "ForwardedHeaders:KnownIPNetworks";
    public const string DataProtectionKeysPathConfigKey = "DataProtection:KeysPath";

    public const string ContentSecurityPolicy =
        "default-src 'self'; " +
        "script-src 'self' 'unsafe-inline'; " +
        "style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data: blob:; " +
        "font-src 'self' data:; " +
        "connect-src 'self' ws: wss:; " +
        "frame-ancestors 'none'; " +
        "base-uri 'self'; " +
        "form-action 'self'";

    /// <summary>
    /// Builds <see cref="ForwardedHeadersOptions"/> without clearing loopback defaults.
    /// Safely skips invalid IP/CIDR entries from configuration.
    /// </summary>
    public static ForwardedHeadersOptions BuildForwardedHeadersOptions(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
        };

        var proxies = configuration.GetSection(KnownProxiesConfigKey).Get<string[]>();
        if (proxies is not null)
        {
            foreach (var raw in proxies)
            {
                if (!string.IsNullOrWhiteSpace(raw) && IPAddress.TryParse(raw.Trim(), out var ip))
                {
                    options.KnownProxies.Add(ip);
                }
            }
        }

        var networks = configuration.GetSection(KnownIPNetworksConfigKey).Get<string[]>();
        if (networks is not null)
        {
            foreach (var raw in networks)
            {
                if (!string.IsNullOrWhiteSpace(raw) && System.Net.IPNetwork.TryParse(raw.Trim(), out var network))
                {
                    options.KnownIPNetworks.Add(network);
                }
            }
        }

        return options;
    }

    public static void ApplySecurityHeaders(IHeaderDictionary headers)
    {
        ArgumentNullException.ThrowIfNull(headers);

        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Content-Security-Policy"] = ContentSecurityPolicy;
    }
}
