using Chandanala.ERP.Domain.Compliance.Security;
using Chandanala.ERP.Web.Localization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace Chandanala.ERP.Web.Auth;

public static class AuthPolicy
{
    public const string CookieName = "chandanala.auth";
    public const string LoginPath = "/login";
    public const string AccessDeniedPath = "/login";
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

        foreach (var role in PharmacyRoles.All)
        {
            options.AddPolicy(role.Name, policy =>
                policy.RequireAuthenticatedUser()
                    .RequireRole(role.Name));
        }
    }

    public static string ResolveSafeReturnUrl(string? returnUrl)
        => CulturePolicy.IsSafeLocalRedirect(returnUrl) ? returnUrl! : "/";
}
