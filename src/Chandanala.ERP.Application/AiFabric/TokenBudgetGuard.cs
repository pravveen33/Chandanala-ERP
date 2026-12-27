using Chandanala.ERP.Application.Core.ModuleToggles;
using Chandanala.ERP.Domain.AiFabric.Entities;
using Chandanala.ERP.Domain.AiFabric.Enums;
using Chandanala.ERP.Domain.Core;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.AiFabric;

public sealed class TokenBudgetGuard : ITokenBudgetGuard
{
    private readonly IAiFabricDbContext _aiFabricDb;
    private readonly IModuleToggleService _moduleToggleService;
    private readonly TimeProvider _timeProvider;

    public TokenBudgetGuard(
        IAiFabricDbContext aiFabricDb,
        IModuleToggleService moduleToggleService,
        TimeProvider timeProvider)
    {
        _aiFabricDb = aiFabricDb ?? throw new ArgumentNullException(nameof(aiFabricDb));
        _moduleToggleService = moduleToggleService ?? throw new ArgumentNullException(nameof(moduleToggleService));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<TokenBudgetDecision> EvaluateAsync(TokenBudgetRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await _moduleToggleService.EnsureEnabledAsync(ModuleToggleCatalog.D9OptionalAI, ct);

        var activePolicies = await _aiFabricDb.BudgetPolicies
            .AsNoTracking()
            .Where(p => p.IsActive)
            .ToListAsync(ct);

        var matchingPolicies = activePolicies
            .Where(p => MatchesScope(p, request))
            .ToList();

        if (matchingPolicies.Count == 0)
        {
            return new TokenBudgetDecision(
                Allowed: true,
                AlertTriggered: false,
                DowngradeSuggested: false,
                Blocked: false);
        }

        var now = _timeProvider.GetUtcNow();
        var dayStart = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);

        var usageRecords = await _aiFabricDb.UsageRecords
            .AsNoTracking()
            .Where(r => r.TenantId == request.TenantId && r.Status != AiUsageStatus.BudgetBlocked)
            .ToListAsync(ct);

        var alertTriggered = false;
        var downgradeSuggested = false;
        string? reason = null;
        AiBudgetScope? matchedScope = null;

        foreach (var policy in matchingPolicies)
        {
            var (currentTokens, currentCost) = AggregateUsageForPolicy(policy, request, usageRecords, dayStart, monthStart);
            var projectedTokens = currentTokens + Math.Max(0, request.EstimatedTokens);
            var projectedCost = currentCost + Math.Max(0m, request.EstimatedCostUsd);

            var exceedsTokens = policy.MaxTokens > 0 && projectedTokens > policy.MaxTokens;
            var exceedsCost = policy.MaxCostUsd > 0m && projectedCost > policy.MaxCostUsd;
            var exceedsRetries = request.RetryAttempt > policy.MaxRetries;

            if (exceedsTokens || exceedsCost || exceedsRetries)
            {
                var exceedReason = exceedsRetries
                    ? $"Retry attempt {request.RetryAttempt} exceeds max retries ({policy.MaxRetries}) for {policy.ScopeType}."
                    : exceedsTokens
                        ? $"Projected tokens ({projectedTokens}) exceed limit ({policy.MaxTokens}) for {policy.ScopeType}."
                        : $"Projected cost (${projectedCost:F4}) exceeds limit (${policy.MaxCostUsd:F4}) for {policy.ScopeType}.";

                if (policy.ActionOnExceed == AiBudgetAction.Block)
                {
                    return new TokenBudgetDecision(
                        Allowed: false,
                        AlertTriggered: true,
                        DowngradeSuggested: false,
                        Blocked: true,
                        Reason: exceedReason,
                        MatchedScope: policy.ScopeType);
                }

                alertTriggered = true;
                matchedScope ??= policy.ScopeType;
                reason ??= exceedReason;

                if (policy.ActionOnExceed == AiBudgetAction.DowngradeModel)
                {
                    downgradeSuggested = true;
                }

                continue;
            }

            var hitsTokenThreshold = policy.MaxTokens > 0
                && (projectedTokens * 100m / policy.MaxTokens) >= policy.AlertThresholdPct;

            var hitsCostThreshold = policy.MaxCostUsd > 0m
                && (projectedCost * 100m / policy.MaxCostUsd) >= policy.AlertThresholdPct;

            if (hitsTokenThreshold || hitsCostThreshold)
            {
                alertTriggered = true;
                matchedScope ??= policy.ScopeType;
                reason ??= $"Usage reached {policy.AlertThresholdPct}% alert threshold for {policy.ScopeType}.";
            }
        }

        return new TokenBudgetDecision(
            Allowed: true,
            AlertTriggered: alertTriggered,
            DowngradeSuggested: downgradeSuggested,
            Blocked: false,
            Reason: reason,
            MatchedScope: matchedScope);
    }

    private static bool MatchesScope(AiBudgetPolicy policy, TokenBudgetRequest request)
    {
        if (policy.ScopeKey == "*")
            return true;

        return policy.ScopeType switch
        {
            AiBudgetScope.User => string.Equals(policy.ScopeKey, request.UserId, StringComparison.OrdinalIgnoreCase),
            AiBudgetScope.Module => string.Equals(policy.ScopeKey, request.ModuleName, StringComparison.OrdinalIgnoreCase),
            AiBudgetScope.Organization => string.Equals(policy.ScopeKey, request.TenantId, StringComparison.OrdinalIgnoreCase),
            AiBudgetScope.Request or AiBudgetScope.Daily or AiBudgetScope.Monthly =>
                string.Equals(policy.ScopeKey, request.TenantId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(policy.ScopeKey, request.ModuleName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(policy.ScopeKey, request.UserId, StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    private static (long Tokens, decimal CostUsd) AggregateUsageForPolicy(
        AiBudgetPolicy policy,
        TokenBudgetRequest request,
        IReadOnlyList<AiUsageRecord> records,
        DateTimeOffset dayStart,
        DateTimeOffset monthStart)
    {
        if (policy.ScopeType == AiBudgetScope.Request)
            return (0L, 0m);

        IEnumerable<AiUsageRecord> scoped = policy.ScopeType switch
        {
            AiBudgetScope.User => records.Where(r => string.Equals(r.UserId, request.UserId, StringComparison.OrdinalIgnoreCase)),
            AiBudgetScope.Module => records.Where(r => string.Equals(r.ModuleName, request.ModuleName, StringComparison.OrdinalIgnoreCase)),
            AiBudgetScope.Daily => records.Where(r => r.CreatedAt >= dayStart),
            AiBudgetScope.Monthly => records.Where(r => r.CreatedAt >= monthStart),
            AiBudgetScope.Organization => records,
            _ => records
        };

        long tokens = 0;
        decimal cost = 0m;
        foreach (var item in scoped)
        {
            tokens += item.TotalTokens;
            cost += item.EstimatedCostUsd;
        }

        return (tokens, cost);
    }
}
