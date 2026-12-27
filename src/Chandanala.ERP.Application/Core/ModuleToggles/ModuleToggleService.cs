using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Core;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Core.ModuleToggles;

public sealed class ModuleToggleService : IModuleToggleService
{
    public static readonly TimeSpan DefaultCacheTtl = TimeSpan.FromSeconds(30);

    private readonly ICoreDbContext _coreDb;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _cacheTtl;
    private readonly SemaphoreSlim _cacheLock = new(1, 1);
    private IReadOnlyDictionary<string, bool>? _cachedStates;
    private DateTimeOffset _cacheExpiresAtUtc;

    public ModuleToggleService(
        ICoreDbContext coreDb,
        TimeProvider timeProvider,
        TimeSpan? cacheTtl = null)
    {
        _coreDb = coreDb ?? throw new ArgumentNullException(nameof(coreDb));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _cacheTtl = cacheTtl ?? DefaultCacheTtl;
    }

    public async Task<bool> IsEnabledAsync(string moduleKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(moduleKey))
            return false;

        var key = moduleKey.Trim();
        var states = await GetSnapshotAsync(ct);

        if (states.TryGetValue(key, out var isEnabled))
        {
            return isEnabled;
        }

        // Locked Foundational defaults stay enabled; unknown/missing Operational or Optional keys fail closed.
        return ModuleToggleCatalog.IsFoundational(key);
    }

    private async Task<IReadOnlyDictionary<string, bool>> GetSnapshotAsync(CancellationToken ct)
    {
        var now = _timeProvider.GetUtcNow();
        if (_cachedStates is not null && now < _cacheExpiresAtUtc)
            return _cachedStates;

        await _cacheLock.WaitAsync(ct);
        try
        {
            now = _timeProvider.GetUtcNow();
            if (_cachedStates is not null && now < _cacheExpiresAtUtc)
                return _cachedStates;

            var allToggles = await _coreDb.ModuleToggles
                .AsNoTracking()
                .ToListAsync(ct);

            var snapshot = new Dictionary<string, bool>(allToggles.Count, StringComparer.OrdinalIgnoreCase);
            foreach (var toggle in allToggles)
            {
                snapshot[toggle.ModuleKey] = toggle.Tier == ModuleToggleTier.Foundational || toggle.IsEnabled;
            }

            _cachedStates = snapshot;
            _cacheExpiresAtUtc = now.Add(_cacheTtl);
            return snapshot;
        }
        finally
        {
            _cacheLock.Release();
        }
    }

    private void InvalidateCache()
    {
        _cachedStates = null;
        _cacheExpiresAtUtc = DateTimeOffset.MinValue;
    }

    public async Task EnsureEnabledAsync(string moduleKey, CancellationToken ct = default)
    {
        if (!await IsEnabledAsync(moduleKey, ct))
        {
            throw new InvalidOperationException($"Module '{moduleKey}' is disabled.");
        }
    }

    public async Task<ModuleToggleDto> SetEnabledAsync(SetModuleToggleRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.ModuleKey))
            throw new ArgumentException("ModuleKey is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new ArgumentException("Reason is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.ChangedBy))
            throw new ArgumentException("ChangedBy is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.ApprovedBy))
            throw new ArgumentException("ApprovedBy is required.", nameof(request));

        var key = request.ModuleKey.Trim();
        var allToggles = await _coreDb.ModuleToggles.ToListAsync(ct);

        var target = allToggles.FirstOrDefault(
            t => string.Equals(t.ModuleKey, key, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Module toggle '{key}' was not found.");

        if (target.Tier == ModuleToggleTier.Foundational && !request.IsEnabled)
        {
            throw new InvalidOperationException(
                $"Foundational module '{target.ModuleKey}' cannot be disabled.");
        }

        var togglesByKey = allToggles.ToDictionary(t => t.ModuleKey, StringComparer.OrdinalIgnoreCase);

        if (request.IsEnabled)
        {
            foreach (var depKey in target.GetDependencyKeys())
            {
                if (!togglesByKey.TryGetValue(depKey, out var dep))
                {
                    throw new InvalidOperationException(
                        $"Cannot enable '{target.ModuleKey}': prerequisite module '{depKey}' is missing.");
                }

                var depEnabled = dep.Tier == ModuleToggleTier.Foundational || dep.IsEnabled;
                if (!depEnabled)
                {
                    throw new InvalidOperationException(
                        $"Cannot enable '{target.ModuleKey}': prerequisite module '{dep.ModuleKey}' is disabled.");
                }
            }
        }
        else
        {
            var activeDependents = allToggles
                .Where(t => t.IsEnabled
                    && !string.Equals(t.ModuleKey, target.ModuleKey, StringComparison.OrdinalIgnoreCase)
                    && t.GetDependencyKeys().Any(d => string.Equals(d, target.ModuleKey, StringComparison.OrdinalIgnoreCase)))
                .Select(t => t.ModuleKey)
                .ToList();

            if (activeDependents.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Cannot disable '{target.ModuleKey}' while dependent module(s) are enabled: {string.Join(", ", activeDependents)}.");
            }
        }

        var now = _timeProvider.GetUtcNow();
        var effectiveFrom = request.EffectiveFromUtc ?? now;
        var oldIsEnabled = target.IsEnabled;

        target.SetEnabled(
            request.IsEnabled,
            request.Reason,
            request.ChangedBy,
            request.ApprovedBy,
            effectiveFrom,
            now);

        var auditLog = ModuleToggleAuditLog.Create(
            target.ModuleKey,
            oldIsEnabled,
            request.IsEnabled,
            request.Reason,
            request.ChangedBy,
            request.ApprovedBy,
            now);

        _coreDb.ModuleToggleAuditLogs.Add(auditLog);
        await _coreDb.SaveChangesAsync(ct);
        InvalidateCache();

        return new ModuleToggleDto(
            target.Id,
            target.ModuleKey,
            target.DisplayName,
            target.Tier,
            target.IsEnabled,
            target.GetDependencyKeys(),
            target.Version,
            target.UpdatedAtUtc);
    }
}
