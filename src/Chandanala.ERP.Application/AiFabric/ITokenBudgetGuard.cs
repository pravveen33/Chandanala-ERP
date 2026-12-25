using Chandanala.ERP.Domain.AiFabric.Enums;

namespace Chandanala.ERP.Application.AiFabric;

public sealed record TokenBudgetRequest(
    string TenantId,
    string UserId,
    string ModuleName,
    int EstimatedTokens,
    decimal EstimatedCostUsd = 0m,
    int RetryAttempt = 0);

public sealed record TokenBudgetDecision(
    bool Allowed,
    bool AlertTriggered,
    bool DowngradeSuggested,
    bool Blocked,
    string? Reason = null,
    AiBudgetScope? MatchedScope = null);

public interface ITokenBudgetGuard
{
    Task<TokenBudgetDecision> EvaluateAsync(TokenBudgetRequest request, CancellationToken ct = default);
}
