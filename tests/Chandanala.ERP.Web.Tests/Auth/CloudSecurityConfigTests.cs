using System.Net;
using Chandanala.ERP.Web.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;

namespace Chandanala.ERP.Web.Tests.Auth;

public sealed class CloudSecurityConfigTests
{
    [Fact]
    public void ApplySecurityHeaders_SetsRequiredBaselineHeaders()
    {
        var context = new DefaultHttpContext();

        CloudSecurityConfig.ApplySecurityHeaders(context.Response.Headers);

        Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"].ToString());
        Assert.Equal("DENY", context.Response.Headers["X-Frame-Options"].ToString());
        Assert.Equal("strict-origin-when-cross-origin", context.Response.Headers["Referrer-Policy"].ToString());

        var csp = context.Response.Headers["Content-Security-Policy"].ToString();
        Assert.Contains("default-src 'self'", csp);
        Assert.Contains("connect-src 'self' ws: wss:", csp);
        Assert.Contains("frame-ancestors 'none'", csp);
    }

    [Fact]
    public void BuildForwardedHeadersOptions_ParsesValidProxiesAndCidrs_SkipsInvalid_AndPreservesLoopback()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{CloudSecurityConfig.KnownProxiesConfigKey}:0"] = "10.0.0.5",
                [$"{CloudSecurityConfig.KnownProxiesConfigKey}:1"] = "not-an-ip",
                [$"{CloudSecurityConfig.KnownProxiesConfigKey}:2"] = "   ",
                [$"{CloudSecurityConfig.KnownIPNetworksConfigKey}:0"] = "10.10.0.0/16",
                [$"{CloudSecurityConfig.KnownIPNetworksConfigKey}:1"] = "999.999.999.999/99"
            })
            .Build();

        var options = CloudSecurityConfig.BuildForwardedHeadersOptions(config);

        Assert.Equal(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto, options.ForwardedHeaders);
        Assert.Contains(IPAddress.IPv6Loopback, options.KnownProxies);
        Assert.Contains(IPAddress.Parse("10.0.0.5"), options.KnownProxies);
        Assert.DoesNotContain(options.KnownProxies, ip => ip.ToString() == "not-an-ip");
        Assert.Contains(options.KnownIPNetworks, n => n.BaseAddress.Equals(IPAddress.Parse("10.10.0.0")) && n.PrefixLength == 16);
    }
}
