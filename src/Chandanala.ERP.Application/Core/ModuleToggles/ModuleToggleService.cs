using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Core;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Core.ModuleToggles;

public sealed class ModuleToggleService : IModuleToggleService
{
    private readonly ICoreDbContext _coreDb;
    private readonly TimeProvider _timeProvider;

    public ModuleToggleService(ICoreDbContext coreDb, TimeProvider timeProvider)
    {
        _coreDb = coreDb ?? throw new ArgumentNullException(nameof(coreDb));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<bool> IsEnabledAsync(string moduleKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(moduleKey))
            return false;

        var key = moduleKey.Trim();
        var toggle = await _coreDb.ModuleToggles
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.ModuleKey == key, ct);

        if (toggle is not null)
        {
            return toggle.Tier == ModuleToggleTier.Foundational || toggle.IsEnabled;
        }

        // Locked Foundational defaults stay enabled; unknown/missing Operational or Optional keys fail closed.
        return ModuleToggleCatalog.IsFoundational(key);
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
