namespace Chandanala.ERP.Application.Core.Settings;

public sealed record StoreSettingsSnapshot(
    Guid TenantId,
    bool AllowQuickAddEnabled,
    DateTimeOffset? UpdatedAtUtc,
    Guid? UpdatedByUserId,
    string? UpdatedByRole,
    bool IsDefaultFallback);

/// <summary>
/// Command to toggle <c>/add</c> quick-add mode for the authenticated tenant.
/// Intentionally omits <c>TenantId</c> so callers cannot spoof another tenant.
/// </summary>
public sealed record UpdateQuickAddToggleCommand(
    bool Enabled,
    string? Reason = null);

public sealed record StoreSettingsActorContext(
    Guid? UserId,
    string? UserName,
    string? Role);

public sealed class StoreSettingsForbiddenException : UnauthorizedAccessException
{
    public StoreSettingsForbiddenException(string message)
        : base(message)
    {
    }
}

public interface IStoreSettingsActorAccessor
{
    Task<StoreSettingsActorContext> GetCurrentActorAsync(CancellationToken ct = default);
}

public interface IStoreSettingsService
{
    Task<StoreSettingsSnapshot> GetCurrentAsync(CancellationToken ct = default);

    Task<StoreSettingsSnapshot> SetQuickAddEnabledAsync(UpdateQuickAddToggleCommand command, CancellationToken ct = default);
}

public static class StoreSettingsAuthorization
{
    private static readonly HashSet<string> AllowedWriterRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Admin",
        "Pharmacist"
    };

    public static bool CanModify(string? role) =>
        !string.IsNullOrWhiteSpace(role) && AllowedWriterRoles.Contains(role.Trim());
}
