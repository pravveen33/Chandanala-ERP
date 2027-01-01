namespace Chandanala.ERP.Application.Abstractions.Services;

/// <summary>
/// Provides the active tenant identifier for the current execution scope.
/// Returns <see langword="null"/> when no tenant is bound (fail-closed).
/// </summary>
public interface ITenantContext
{
    Guid? CurrentTenantId { get; }
}
