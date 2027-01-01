using System.Security.Claims;
using Chandanala.ERP.Infrastructure.Persistence.Tenancy;

namespace Chandanala.ERP.Web.Auth;

/// <summary>
/// Resolves and binds the authenticated principal's verified <c>tenant_id</c> claim
/// into the scoped <see cref="TenantContext"/> with strict fail-closed semantics.
/// </summary>
public static class TenantClaimResolver
{
    public static Guid? TryResolveTenantId(ClaimsPrincipal? principal)
    {
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var raw = principal.FindFirst(AuthPolicy.TenantIdClaimType)?.Value;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return Guid.TryParse(raw.Trim(), out var tenantId) && tenantId != Guid.Empty
            ? tenantId
            : null;
    }

    public static void BindTenantFromPrincipal(TenantContext tenantContext, ClaimsPrincipal? principal)
    {
        ArgumentNullException.ThrowIfNull(tenantContext);

        var tenantId = TryResolveTenantId(principal);
        if (tenantId.HasValue)
        {
            tenantContext.SetTenant(tenantId.Value);
        }
        else
        {
            tenantContext.Clear();
        }
    }
}
