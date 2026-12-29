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

    [Theory]
    [InlineData(null, null, null, true, null)]
    [InlineData("", "   ", "\t", true, null)]
    [InlineData("36abcde1234f1z5", "abcde1234f", "12345678901234", true, null)]
    [InlineData("SHORT", null, null, false, "gstin")]
    [InlineData(null, "12345", null, false, "pan")]
    [InlineData(null, null, "12345", false, "fssai")]
    [InlineData(null, null, "1234567890123A", false, "fssai")]
    public void ValidateOptionalTaxFields_AllowsBlankAndValid_RejectsInvalidNonEmpty(
        string? gstin,
        string? pan,
        string? fssai,
        bool expectedValid,
        string? expectedErrorCode)
    {
        var (isValid, errorCode) = AuthPolicy.ValidateOptionalTaxFields(gstin, pan, fssai);
        Assert.Equal(expectedValid, isValid);
        Assert.Equal(expectedErrorCode, errorCode);
    }

    [Theory]
    [InlineData(null, true, null)]
    [InlineData("   ", true, null)]
    [InlineData("2029-03-31", true, "2029-03-31")]
    [InlineData("31-03-2029", true, "2029-03-31")]
    [InlineData("03/31/2029", true, "2029-03-31")]
    [InlineData("not-a-date", false, null)]
    public void TryParseOptionalDate_HandlesBlankAndMultipleLocales(
        string? raw,
        bool expectedResult,
        string? expectedIsoDate)
    {
        var ok = AuthPolicy.TryParseOptionalDate(raw, out var parsed);
        Assert.Equal(expectedResult, ok);
        Assert.Equal(expectedIsoDate, parsed?.ToString("yyyy-MM-dd"));
    }

    [Fact]
    public void IsValidAddressLine1_Enforces250CharLimit()
    {
        Assert.False(AuthPolicy.IsValidAddressLine1(null));
        Assert.False(AuthPolicy.IsValidAddressLine1("   "));
        Assert.True(AuthPolicy.IsValidAddressLine1(new string('A', 250)));
        Assert.False(AuthPolicy.IsValidAddressLine1(new string('A', 251)));
    }

    [Theory]
    [InlineData("Telangana", true, "Telangana")]
    [InlineData("telangana", true, "Telangana")]
    [InlineData("  Andhra Pradesh  ", true, "Andhra Pradesh")]
    [InlineData("Delhi", true, "Delhi")]
    [InlineData("InvalidState", false, null)]
    [InlineData("", false, null)]
    [InlineData(null, false, null)]
    public void TryNormalizeIndianState_AcceptsCanonicalAndRejectsInvalid(
        string? rawState,
        bool expectedOk,
        string? expectedCanonical)
    {
        var ok = AuthPolicy.TryNormalizeIndianState(rawState, out var canonical);
        Assert.Equal(expectedOk, ok);
        Assert.Equal(expectedCanonical, canonical);
    }
}
