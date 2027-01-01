using System.Globalization;
using Chandanala.ERP.Web.Localization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace Chandanala.ERP.Web.Auth;

public static class AuthPolicy
{
    public const string CookieName = "chandanala.auth";
    public const string TenantIdClaimType = "tenant_id";
    public const string LoginPath = "/login";
    public const string AccessDeniedPath = "/login";
    public const string ErpMergeAdminPolicy = "ErpMergeAdmin";
    public const string AllowPublicSignupConfigKey = "Auth:AllowPublicSignup";
    public const string PostgresUniqueViolationSqlState = "23505";
    public const int MaxAddressLine1Length = 250;
    public static readonly TimeSpan SessionDuration = TimeSpan.FromHours(8);

    public static readonly IReadOnlyList<string> IndianStatesAndUTs =
    [
        "Andhra Pradesh",
        "Arunachal Pradesh",
        "Assam",
        "Bihar",
        "Chhattisgarh",
        "Goa",
        "Gujarat",
        "Haryana",
        "Himachal Pradesh",
        "Jharkhand",
        "Karnataka",
        "Kerala",
        "Madhya Pradesh",
        "Maharashtra",
        "Manipur",
        "Meghalaya",
        "Mizoram",
        "Nagaland",
        "Odisha",
        "Punjab",
        "Rajasthan",
        "Sikkim",
        "Tamil Nadu",
        "Telangana",
        "Tripura",
        "Uttar Pradesh",
        "Uttarakhand",
        "West Bengal",
        "Andaman and Nicobar Islands",
        "Chandigarh",
        "Dadra and Nagar Haveli and Daman and Diu",
        "Delhi",
        "Jammu and Kashmir",
        "Ladakh",
        "Lakshadweep",
        "Puducherry"
    ];

    public static void ConfigureCookieOptions(CookieAuthenticationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.LoginPath = LoginPath;
        options.AccessDeniedPath = AccessDeniedPath;
        options.ExpireTimeSpan = SessionDuration;
        options.SlidingExpiration = true;
        options.Cookie.Name = CookieName;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    }

    public static void ConfigureAuthorizationOptions(AuthorizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.FallbackPolicy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .Build();

        options.AddPolicy(ErpMergeAdminPolicy, policy =>
            policy.RequireAuthenticatedUser()
                  .RequireRole("Admin", "Administrator", "Owner"));
    }

    public static string ResolveSafeReturnUrl(string? returnUrl)
        => CulturePolicy.IsSafeLocalRedirect(returnUrl) ? returnUrl! : "/";

    public static bool IsSignupAllowed(bool hasActiveOwner, bool allowPublicSignup)
        => !hasActiveOwner || allowPublicSignup;

    public static bool IsUniqueViolationSqlState(string? sqlState)
        => string.Equals(sqlState, PostgresUniqueViolationSqlState, StringComparison.Ordinal);

    public static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static string? NormalizeOptionalUpper(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToUpperInvariant();

    public static (bool IsValid, string? ErrorCode) ValidateOptionalTaxFields(
        string? gstin,
        string? panNumber,
        string? fssaiNumber)
    {
        var normGstin = NormalizeOptionalUpper(gstin);
        if (normGstin is not null && normGstin.Length != 15)
            return (false, "gstin");

        var normPan = NormalizeOptionalUpper(panNumber);
        if (normPan is not null && normPan.Length != 10)
            return (false, "pan");

        var normFssai = NormalizeOptional(fssaiNumber);
        if (normFssai is not null && (normFssai.Length != 14 || !normFssai.All(char.IsAsciiDigit)))
            return (false, "fssai");

        return (true, null);
    }

    public static bool TryParseOptionalDate(string? raw, out DateOnly? parsedDate)
    {
        parsedDate = null;
        if (string.IsNullOrWhiteSpace(raw))
            return true;

        string[] formats = ["yyyy-MM-dd", "dd-MM-yyyy", "MM/dd/yyyy"];
        if (DateOnly.TryParseExact(raw.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            parsedDate = date;
            return true;
        }

        return false;
    }

    public static bool IsValidAddressLine1(string? addressLine1)
    {
        if (string.IsNullOrWhiteSpace(addressLine1))
            return false;

        return addressLine1.Trim().Length <= MaxAddressLine1Length;
    }

    public static bool TryNormalizeIndianState(string? rawState, out string? canonicalState)
    {
        canonicalState = null;
        if (string.IsNullOrWhiteSpace(rawState))
            return false;

        var trimmed = rawState.Trim();
        foreach (var entry in IndianStatesAndUTs)
        {
            if (string.Equals(entry, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                canonicalState = entry;
                return true;
            }
        }

        return false;
    }
}
