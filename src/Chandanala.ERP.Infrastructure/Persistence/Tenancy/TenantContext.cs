using Chandanala.ERP.Application.Abstractions.Services;

namespace Chandanala.ERP.Infrastructure.Persistence.Tenancy;

/// <summary>
/// Scoped, mutable holder for the active tenant identifier.
/// Defaults to <see langword="null"/> so database access fails closed until explicitly bound.
/// </summary>
public sealed class TenantContext : ITenantContext
{
    public Guid? CurrentTenantId { get; private set; }

    public void SetTenant(Guid tenantId)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("Tenant identifier must not be empty.", nameof(tenantId));
        }

        CurrentTenantId = tenantId;
    }

    public void Clear()
    {
        CurrentTenantId = null;
    }
}
