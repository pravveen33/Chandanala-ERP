using Chandanala.ERP.Web.Localization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace Chandanala.ERP.Web.Auth;

public static class AuthPolicy
{
    public const string CookieName = "chandanala.auth";
    public const string LoginPath = "/login";
    public const string AccessDeniedPath = "/login";
    public const string ErpMergeAdminPolicy = "ErpMergeAdmin";
    public const string AllowPublicSignupConfigKey = "Auth:AllowPublicSignup";
    public const string PostgresUniqueViolationSqlState = "23505";
    public static readonly TimeSpan SessionDuration = TimeSpan.FromHours(8);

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
}
