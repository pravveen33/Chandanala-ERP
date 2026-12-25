using Chandanala.ERP.Domain.AiFabric.Enums;
using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.AiFabric.Entities;

public sealed class AiBudgetPolicy : AuditableEntity
{
    private AiBudgetPolicy()
    {
    }

    public AiBudgetScope ScopeType { get; private set; }

    public string ScopeKey { get; private set; } = string.Empty;

    public long MaxTokens { get; private set; }

    public decimal MaxCostUsd { get; private set; }

    public int MaxRetries { get; private set; }

    public int AlertThresholdPct { get; private set; } = 80;

    public AiBudgetAction ActionOnExceed { get; private set; } = AiBudgetAction.Block;

    public bool IsActive { get; private set; } = true;

    public static AiBudgetPolicy Create(
        AiBudgetScope scopeType,
        string scopeKey,
        long maxTokens,
        decimal maxCostUsd,
        int maxRetries,
        int alertThresholdPct,
        AiBudgetAction actionOnExceed,
        bool isActive = true)
    {
        if (string.IsNullOrWhiteSpace(scopeKey))
            throw new ArgumentException("ScopeKey is required.", nameof(scopeKey));

        if (maxTokens < 0)
            throw new ArgumentOutOfRangeException(nameof(maxTokens), "MaxTokens cannot be negative.");

        if (maxCostUsd < 0m)
            throw new ArgumentOutOfRangeException(nameof(maxCostUsd), "MaxCostUsd cannot be negative.");

        if (maxRetries < 0)
            throw new ArgumentOutOfRangeException(nameof(maxRetries), "MaxRetries cannot be negative.");

        if (alertThresholdPct is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(alertThresholdPct), "AlertThresholdPct must be between 1 and 100.");

        return new AiBudgetPolicy
        {
            ScopeType = scopeType,
            ScopeKey = scopeKey.Trim(),
            MaxTokens = maxTokens,
            MaxCostUsd = maxCostUsd,
            MaxRetries = maxRetries,
            AlertThresholdPct = alertThresholdPct,
            ActionOnExceed = actionOnExceed,
            IsActive = isActive
        };
    }
}
