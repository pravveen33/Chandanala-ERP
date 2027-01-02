using System.Security.Claims;
using Chandanala.ERP.Application.DocIntel.Suppliers;
using Microsoft.AspNetCore.Components.Authorization;

namespace Chandanala.ERP.Web.Auth;

public sealed class WebSupplierLinkActorAccessor : ISupplierLinkActorAccessor
{
    private readonly AuthenticationStateProvider _authStateProvider;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public WebSupplierLinkActorAccessor(
        AuthenticationStateProvider authStateProvider,
        IHttpContextAccessor httpContextAccessor)
    {
        _authStateProvider = authStateProvider ?? throw new ArgumentNullException(nameof(authStateProvider));
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
    }

    public async Task<SupplierActorContext> GetCurrentActorAsync(CancellationToken ct = default)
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
            return new SupplierActorContext(null, null, null);
        }

        Guid? userId = Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var parsed)
            ? parsed
            : null;
        var roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
        var effectiveRole =
            roles.FirstOrDefault(r => string.Equals(r, "Admin", StringComparison.OrdinalIgnoreCase))
            ?? roles.FirstOrDefault(r => string.Equals(r, "Pharmacist", StringComparison.OrdinalIgnoreCase))
            ?? roles.FirstOrDefault();

        return new SupplierActorContext(userId, user.Identity?.Name, effectiveRole);
    }
}
