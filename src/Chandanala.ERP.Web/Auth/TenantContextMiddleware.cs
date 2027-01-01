using Chandanala.ERP.Infrastructure.Persistence.Tenancy;

namespace Chandanala.ERP.Web.Auth;

/// <summary>
/// Binds the scoped <see cref="TenantContext"/> from <see cref="HttpContext.User"/> on every
/// HTTP request after authentication and clears it on exit so no state can bleed across scopes.
/// </summary>
public sealed class TenantContextMiddleware
{
    private readonly RequestDelegate _next;

    public TenantContextMiddleware(RequestDelegate next)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
    }

    public async Task InvokeAsync(HttpContext context, TenantContext tenantContext)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(tenantContext);

        TenantClaimResolver.BindTenantFromPrincipal(tenantContext, context.User);
        try
        {
            await _next(context).ConfigureAwait(false);
        }
        finally
        {
            tenantContext.Clear();
        }
    }
}
