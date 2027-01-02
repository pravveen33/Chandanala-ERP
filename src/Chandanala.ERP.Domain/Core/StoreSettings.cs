namespace Chandanala.ERP.Domain.Core;

/// <summary>
/// Tenant-scoped store configuration persisted in <c>core.store_settings</c> with FORCE RLS.
/// Defaults fail-closed (<see cref="AllowQuickAddEnabled"/> = <see langword="false"/>).
/// </summary>
public sealed class StoreSettings
{
    private StoreSettings()
    {
    }

    public Guid TenantId { get; private set; }

    public bool AllowQuickAddEnabled { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public Guid? UpdatedByUserId { get; private set; }

    public string? UpdatedByRole { get; private set; }

    public static StoreSettings Create(
        Guid tenantId,
        bool allowQuickAddEnabled,
        Guid? updatedByUserId,
        string? updatedByRole,
        DateTimeOffset updatedAtUtc)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("TenantId must not be empty.", nameof(tenantId));
        }

        return new StoreSettings
        {
            TenantId = tenantId,
            AllowQuickAddEnabled = allowQuickAddEnabled,
            UpdatedByUserId = updatedByUserId == Guid.Empty ? null : updatedByUserId,
            UpdatedByRole = NormalizeRole(updatedByRole),
            UpdatedAtUtc = updatedAtUtc
        };
    }

    public void SetQuickAddEnabled(
        bool enabled,
        Guid? updatedByUserId,
        string? updatedByRole,
        DateTimeOffset updatedAtUtc)
    {
        AllowQuickAddEnabled = enabled;
        UpdatedByUserId = updatedByUserId == Guid.Empty ? null : updatedByUserId;
        UpdatedByRole = NormalizeRole(updatedByRole);
        UpdatedAtUtc = updatedAtUtc;
    }

    private static string? NormalizeRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role))
        {
            return null;
        }

        var trimmed = role.Trim();
        return trimmed.Length > 64 ? trimmed[..64] : trimmed;
    }
}
