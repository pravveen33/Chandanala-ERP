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

        var erpMergePolicy = options.GetPolicy(AuthPolicy.ErpMergeAdminPolicy);
        Assert.NotNull(erpMergePolicy);
        var roleRequirement = Assert.Single(erpMergePolicy!.Requirements.OfType<RolesAuthorizationRequirement>());
        Assert.Contains("Admin", roleRequirement.AllowedRoles);
        Assert.Contains("Administrator", roleRequirement.AllowedRoles);
        Assert.Contains("Owner", roleRequirement.AllowedRoles);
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

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void IsSignupAllowed_EnforcesBootstrapOnlyUnlessExplicitlyOverridden(
        bool hasActiveOwner,
        bool allowPublicSignup,
        bool expected)
    {
        Assert.Equal(expected, AuthPolicy.IsSignupAllowed(hasActiveOwner, allowPublicSignup));
    }

    [Theory]
    [InlineData("23505", true)]
    [InlineData("23503", false)]
    [InlineData("42P01", false)]
    [InlineData(null, false)]
    [InlineData("", false)]
    public void IsUniqueViolationSqlState_MatchesOnlyPostgres23505(string? sqlState, bool expected)
    {
        Assert.Equal(expected, AuthPolicy.IsUniqueViolationSqlState(sqlState));
    }
}
