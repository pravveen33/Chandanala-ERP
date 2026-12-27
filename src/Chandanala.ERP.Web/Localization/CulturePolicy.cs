namespace Chandanala.ERP.Web.Localization;

public static class CulturePolicy
{
    public const string DefaultCulture = "en-IN";

    public static readonly string[] SupportedCultures =
    [
        "en-IN",
        "te-IN",
        "hi-IN"
    ];

    public static bool IsSupportedCulture(string? culture)
    {
        if (string.IsNullOrWhiteSpace(culture))
            return false;

        return SupportedCultures.Contains(culture.Trim(), StringComparer.OrdinalIgnoreCase);
    }

    public static string ResolveSupportedCulture(string? culture)
    {
        if (string.IsNullOrWhiteSpace(culture))
            return DefaultCulture;

        var trimmed = culture.Trim();
        var match = SupportedCultures.FirstOrDefault(c => string.Equals(c, trimmed, StringComparison.OrdinalIgnoreCase));
        return match ?? DefaultCulture;
    }

    public static bool IsSafeLocalRedirect(string? redirectUri)
    {
        if (string.IsNullOrWhiteSpace(redirectUri))
            return false;

        if (redirectUri.Contains('\r') || redirectUri.Contains('\n'))
            return false;

        if (!redirectUri.StartsWith('/'))
            return false;

        if (redirectUri.StartsWith("//", StringComparison.Ordinal)
            || redirectUri.StartsWith("/\\", StringComparison.Ordinal))
        {
            return false;
        }

        return true;
    }

    public static string SanitizeRedirectUri(string? redirectUri)
        => IsSafeLocalRedirect(redirectUri) ? redirectUri! : "/";
}
