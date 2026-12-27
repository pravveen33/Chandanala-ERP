using Chandanala.ERP.Domain.Compliance.Security;
using Chandanala.ERP.Web.Auth;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Http;

namespace Chandanala.ERP.Web.Tests.Auth;

public sealed class AuthPolicyTests
{
    [Fact]
    public void ConfigureCookieOptions_SetsSecureDefaults()
    {
        var options = new CookieAuthenticationOptions();

        AuthPolicy.ConfigureCookieOptions(options);

        Assert.Equal("chandanala.auth", options.Cookie.Name);
        Assert.True(options.Cookie.HttpOnly);
        Assert.Equal(SameSiteMode.Lax, options.Cookie.SameSite);
        Assert.Equal(CookieSecurePolicy.SameAsRequest, options.Cookie.SecurePolicy);
        Assert.Equal("/login", options.LoginPath);
        Assert.Equal("/login", options.AccessDeniedPath);
        Assert.Equal(TimeSpan.FromHours(8), options.ExpireTimeSpan);
        Assert.True(options.SlidingExpiration);
    }

    [Fact]
    public void ConfigureAuthorizationOptions_RequiresAuthenticatedUserByDefault()
    {
        var options = new AuthorizationOptions();

        AuthPolicy.ConfigureAuthorizationOptions(options);

        Assert.NotNull(options.FallbackPolicy);
        Assert.Contains(
            options.FallbackPolicy!.Requirements,
            r => r is DenyAnonymousAuthorizationRequirement);
    }

    [Fact]
    public void ConfigureAuthorizationOptions_RegistersNamedPoliciesForAllPharmacyRoles()
    {
        var options = new AuthorizationOptions();

        AuthPolicy.ConfigureAuthorizationOptions(options);

        foreach (var role in PharmacyRoles.All)
        {
            var policy = options.GetPolicy(role.Name);
            Assert.NotNull(policy);
            Assert.Contains(policy!.Requirements, r => r is DenyAnonymousAuthorizationRequirement);
            Assert.Contains(
                policy.Requirements,
                r => r is RolesAuthorizationRequirement req && req.AllowedRoles.Contains(role.Name));
        }
    }

    [Theory]
    [InlineData("/sales", "/sales")]
    [InlineData("/stock?filter=low-stock", "/stock?filter=low-stock")]
    [InlineData("/", "/")]
    [InlineData("https://evil.example", "/")]
    [InlineData("//evil.example", "/")]
    [InlineData("/\\evil.example", "/")]
    [InlineData("", "/")]
    [InlineData(null, "/")]
    public void ResolveSafeReturnUrl_RejectsExternalAndInvalidUrls(string? returnUrl, string expected)
    {
        var result = AuthPolicy.ResolveSafeReturnUrl(returnUrl);
        Assert.Equal(expected, result);
    }
}
