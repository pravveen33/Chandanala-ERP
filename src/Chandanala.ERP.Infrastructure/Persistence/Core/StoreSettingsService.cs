using Chandanala.ERP.Application.Abstractions.Services;
using Chandanala.ERP.Application.Core.Settings;
using Chandanala.ERP.Domain.Administration.Entities;
using Chandanala.ERP.Domain.Core;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Infrastructure.Persistence.Core;

public interface IStoreSettingsAtomicStore
{
    Task<StoreSettings?> GetByTenantIdAsync(Guid tenantId, CancellationToken ct = default);

    Task<StoreSettings> UpsertWithAuditAsync(
        Guid tenantId,
        bool newEnabled,
        StoreSettingsActorContext actor,
        string? reason,
        DateTimeOffset utcNow,
        CancellationToken ct = default);
}

public sealed class StoreSettingsService : IStoreSettingsService
{
    public const string AuditModuleName = "Core.StoreSettings";

    private readonly ITenantContext _tenantContext;
    private readonly IStoreSettingsActorAccessor _actorAccessor;
    private readonly IStoreSettingsAtomicStore _store;
    private readonly TimeProvider _timeProvider;

    public StoreSettingsService(
        ITenantContext tenantContext,
        IStoreSettingsActorAccessor actorAccessor,
        IStoreSettingsAtomicStore store,
        TimeProvider timeProvider)
    {
        _tenantContext = tenantContext ?? throw new ArgumentNullException(nameof(tenantContext));
        _actorAccessor = actorAccessor ?? throw new ArgumentNullException(nameof(actorAccessor));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<StoreSettingsSnapshot> GetCurrentAsync(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.CurrentTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return new StoreSettingsSnapshot(
                TenantId: Guid.Empty,
                AllowQuickAddEnabled: false,
                UpdatedAtUtc: null,
                UpdatedByUserId: null,
                UpdatedByRole: null,
                IsDefaultFallback: true);
        }

        var existing = await _store.GetByTenantIdAsync(tenantId.Value, ct).ConfigureAwait(false);
        if (existing is null)
        {
            return new StoreSettingsSnapshot(
                TenantId: tenantId.Value,
                AllowQuickAddEnabled: false,
                UpdatedAtUtc: null,
                UpdatedByUserId: null,
                UpdatedByRole: null,
                IsDefaultFallback: true);
        }

        return new StoreSettingsSnapshot(
            TenantId: existing.TenantId,
            AllowQuickAddEnabled: existing.AllowQuickAddEnabled,
            UpdatedAtUtc: existing.UpdatedAtUtc,
            UpdatedByUserId: existing.UpdatedByUserId,
            UpdatedByRole: existing.UpdatedByRole,
            IsDefaultFallback: false);
    }

    public async Task<StoreSettingsSnapshot> SetQuickAddEnabledAsync(
        UpdateQuickAddToggleCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actor = await _actorAccessor.GetCurrentActorAsync(ct).ConfigureAwait(false);
        if (!StoreSettingsAuthorization.CanModify(actor.Role))
        {
            throw new StoreSettingsForbiddenException(
                "Only Admin or Pharmacist roles are authorized to update store settings.");
        }

        var tenantId = _tenantContext.CurrentTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            throw new StoreSettingsForbiddenException(
                "Authenticated tenant context is required to update store settings.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var updated = await _store.UpsertWithAuditAsync(
            tenantId.Value,
            command.Enabled,
            actor,
            command.Reason,
            nowUtc,
            ct).ConfigureAwait(false);

        return new StoreSettingsSnapshot(
            TenantId: updated.TenantId,
            AllowQuickAddEnabled: updated.AllowQuickAddEnabled,
            UpdatedAtUtc: updated.UpdatedAtUtc,
            UpdatedByUserId: updated.UpdatedByUserId,
            UpdatedByRole: updated.UpdatedByRole,
            IsDefaultFallback: false);
    }

    public const int MaxAuditReasonLength = 200;

    public static string BuildAuditDetails(
        Guid tenantId,
        StoreSettingsActorContext actor,
        bool? previousEnabled,
        bool newEnabled,
        string? reason,
        DateTimeOffset utcNow)
    {
        var oldVal = previousEnabled.HasValue ? previousEnabled.Value.ToString() : "default(false)";
        var actorId = actor.UserId?.ToString("D") ?? "unknown";
        var sanitizedReason = SanitizeReason(reason);
        var reasonPart = sanitizedReason is null ? string.Empty : $"; reason={sanitizedReason}";
        return $"tenant={tenantId:D}; actor={actorId}; role={actor.Role}; allow_quick_add={oldVal}->{newEnabled}; at={utcNow:O}{reasonPart}";
    }

    public static string? SanitizeReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return null;
        }

        var flattened = reason.Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal)
            .Trim();

        if (flattened.Length == 0)
        {
            return null;
        }

        return flattened.Length > MaxAuditReasonLength
            ? flattened[..MaxAuditReasonLength]
            : flattened;
    }
}

public sealed class CoreDbStoreSettingsAtomicStore : IStoreSettingsAtomicStore
{
    private readonly IDbContextFactory<CoreDbContext> _coreDbFactory;

    public CoreDbStoreSettingsAtomicStore(IDbContextFactory<CoreDbContext> coreDbFactory)
    {
        _coreDbFactory = coreDbFactory ?? throw new ArgumentNullException(nameof(coreDbFactory));
    }

    public async Task<StoreSettings?> GetByTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        await using var coreDb = await _coreDbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        return await coreDb.StoreSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.TenantId == tenantId, ct)
            .ConfigureAwait(false);
    }

    public async Task<StoreSettings> UpsertWithAuditAsync(
        Guid tenantId,
        bool newEnabled,
        StoreSettingsActorContext actor,
        string? reason,
        DateTimeOffset utcNow,
        CancellationToken ct = default)
    {
        await using var coreDb = await _coreDbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);

        await using var transaction = coreDb.Database.IsRelational()
            ? await coreDb.Database.BeginTransactionAsync(ct).ConfigureAwait(false)
            : null;

        try
        {
            var entity = await coreDb.StoreSettings
                .FirstOrDefaultAsync(s => s.TenantId == tenantId, ct)
                .ConfigureAwait(false);

            bool? previousEnabled = entity?.AllowQuickAddEnabled;

            if (entity is null)
            {
                entity = StoreSettings.Create(tenantId, newEnabled, actor.UserId, actor.Role, utcNow);
                coreDb.StoreSettings.Add(entity);
            }
            else
            {
                entity.SetQuickAddEnabled(newEnabled, actor.UserId, actor.Role, utcNow);
            }

            await coreDb.SaveChangesAsync(ct).ConfigureAwait(false);

            coreDb.AuditLogs.Add(AuditLog.Create(
                module: StoreSettingsService.AuditModuleName,
                entityName: nameof(StoreSettings),
                entityId: tenantId.ToString("D"),
                action: AuditActions.Update,
                details: StoreSettingsService.BuildAuditDetails(tenantId, actor, previousEnabled, newEnabled, reason, utcNow)));

            await coreDb.SaveChangesAsync(ct).ConfigureAwait(false);

            if (transaction is not null)
            {
                await transaction.CommitAsync(ct).ConfigureAwait(false);
            }

            return entity;
        }
        catch
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync(ct).ConfigureAwait(false);
            }

            throw;
        }
    }
}
