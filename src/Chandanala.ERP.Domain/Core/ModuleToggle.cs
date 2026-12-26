using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Core;

public sealed class ModuleToggle : BaseEntity
{
    private ModuleToggle()
    {
    }

    public string ModuleKey { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;

    public ModuleToggleTier Tier { get; private set; }

    public bool IsEnabled { get; private set; }

    public string DependsOnKeys { get; private set; } = string.Empty;

    public string? Reason { get; private set; }

    public string? ChangedBy { get; private set; }

    public string? ApprovedBy { get; private set; }

    public int Version { get; private set; } = 1;

    public DateTimeOffset EffectiveFromUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public uint RowVersion { get; private set; }

    public IReadOnlyList<string> GetDependencyKeys()
    {
        if (string.IsNullOrWhiteSpace(DependsOnKeys))
            return [];

        return DependsOnKeys
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    public static ModuleToggle Create(
        string moduleKey,
        string displayName,
        ModuleToggleTier tier,
        bool isEnabled,
        string? dependsOnKeys = null,
        string? reason = null,
        string? changedBy = null,
        string? approvedBy = null,
        DateTimeOffset? effectiveFromUtc = null,
        Guid? id = null)
    {
        if (string.IsNullOrWhiteSpace(moduleKey))
            throw new ArgumentException("ModuleKey is required.", nameof(moduleKey));

        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("DisplayName is required.", nameof(displayName));

        var effective = effectiveFromUtc ?? DateTimeOffset.UtcNow;

        return new ModuleToggle
        {
            Id = id is { } explicitId && explicitId != Guid.Empty ? explicitId : Guid.NewGuid(),
            ModuleKey = moduleKey.Trim(),
            DisplayName = displayName.Trim(),
            Tier = tier,
            IsEnabled = tier == ModuleToggleTier.Foundational || isEnabled,
            DependsOnKeys = string.IsNullOrWhiteSpace(dependsOnKeys) ? string.Empty : dependsOnKeys.Trim(),
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            ChangedBy = string.IsNullOrWhiteSpace(changedBy) ? null : changedBy.Trim(),
            ApprovedBy = string.IsNullOrWhiteSpace(approvedBy) ? null : approvedBy.Trim(),
            Version = 1,
            EffectiveFromUtc = effective,
            UpdatedAtUtc = effective
        };
    }

    public void SetEnabled(
        bool newIsEnabled,
        string reason,
        string changedBy,
        string approvedBy,
        DateTimeOffset effectiveFromUtc,
        DateTimeOffset updatedAtUtc)
    {
        if (Tier == ModuleToggleTier.Foundational && !newIsEnabled)
        {
            throw new InvalidOperationException(
                $"Foundational module '{ModuleKey}' cannot be disabled.");
        }

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Reason is required.", nameof(reason));

        if (string.IsNullOrWhiteSpace(changedBy))
            throw new ArgumentException("ChangedBy is required.", nameof(changedBy));

        if (string.IsNullOrWhiteSpace(approvedBy))
            throw new ArgumentException("ApprovedBy is required.", nameof(approvedBy));

        IsEnabled = newIsEnabled;
        Reason = reason.Trim();
        ChangedBy = changedBy.Trim();
        ApprovedBy = approvedBy.Trim();
        Version++;
        EffectiveFromUtc = effectiveFromUtc;
        UpdatedAtUtc = updatedAtUtc;
    }
}
