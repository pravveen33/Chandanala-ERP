using System.Security.Claims;
using Chandanala.ERP.Application.Core.Settings;
using Microsoft.AspNetCore.Components.Authorization;

namespace Chandanala.ERP.Web.Auth;

/// <summary>
/// Resolves the authenticated actor for <see cref="IStoreSettingsService"/> across both
/// Blazor Server circuits (<see cref="AuthenticationStateProvider"/>) and HTTP requests.
/// </summary>
public sealed class WebStoreSettingsActorAccessor : IStoreSettingsActorAccessor
{
    private readonly AuthenticationStateProvider _authStateProvider;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public WebStoreSettingsActorAccessor(
        AuthenticationStateProvider authStateProvider,
        IHttpContextAccessor httpContextAccessor)
    {
        _authStateProvider = authStateProvider ?? throw new ArgumentNullException(nameof(authStateProvider));
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
    }

    public async Task<StoreSettingsActorContext> GetCurrentActorAsync(CancellationToken ct = default)
    {
        ClaimsPrincipal? user = null;
        try
        {
            var state = await _authStateProvider.GetAuthenticationStateAsync().ConfigureAwait(false);
            user = state.User;
        }
        catch
        {
            user = _httpContextAccessor.HttpContext?.User;
        }

        if (user?.Identity?.IsAuthenticated != true)
        {
            return new StoreSettingsActorContext(null, null, null);
        }

        Guid? userId = Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var parsed)
            ? parsed
            : null;
        var userName = user.Identity?.Name;
        var roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();

        // Prefer privileged role matching server-side authorization matrix when user holds multiple roles.
        var effectiveRole =
            roles.FirstOrDefault(r => string.Equals(r, "Admin", StringComparison.OrdinalIgnoreCase))
            ?? roles.FirstOrDefault(r => string.Equals(r, "Pharmacist", StringComparison.OrdinalIgnoreCase))
            ?? roles.FirstOrDefault();

        return new StoreSettingsActorContext(userId, userName, effectiveRole);
    }
}
