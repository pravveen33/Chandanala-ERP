using Chandanala.ERP.Domain.AiFabric.Enums;
using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.AiFabric.Entities;

public sealed class AiUsageRecord : AuditableEntity
{
    private AiUsageRecord()
    {
    }

    public string CorrelationId { get; private set; } = string.Empty;

    public string TenantId { get; private set; } = string.Empty;

    public string UserId { get; private set; } = string.Empty;

    public string ModuleName { get; private set; } = string.Empty;

    public string TaskType { get; private set; } = string.Empty;

    public string ProviderName { get; private set; } = string.Empty;

    public string ModelId { get; private set; } = string.Empty;

    public string? PromptTemplateId { get; private set; }

    public string? PromptVersion { get; private set; }

    public int InputTokens { get; private set; }

    public int CachedInputTokens { get; private set; }

    public int OutputTokens { get; private set; }

    public int ReasoningTokens { get; private set; }

    public int RetryAttempt { get; private set; }

    public decimal EstimatedCostUsd { get; private set; }

    public decimal EstimatedCostInr { get; private set; }

    public int LatencyMs { get; private set; }

    public AiCacheStatus CacheStatus { get; private set; }

    public AiUsageStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public int TotalTokens => InputTokens + OutputTokens + ReasoningTokens;

    public static AiUsageRecord Create(
        string correlationId,
        string tenantId,
        string userId,
        string moduleName,
        string taskType,
        string providerName,
        string modelId,
        int inputTokens,
        int cachedInputTokens,
        int outputTokens,
        int reasoningTokens,
        int retryAttempt,
        decimal estimatedCostUsd,
        decimal estimatedCostInr,
        int latencyMs,
        AiCacheStatus cacheStatus,
        AiUsageStatus status,
        DateTimeOffset createdAt,
        string? promptTemplateId = null,
        string? promptVersion = null)
    {
        if (string.IsNullOrWhiteSpace(correlationId))
            throw new ArgumentException("CorrelationId is required.", nameof(correlationId));

        if (string.IsNullOrWhiteSpace(tenantId))
            throw new ArgumentException("TenantId is required.", nameof(tenantId));

        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("UserId is required.", nameof(userId));

        if (string.IsNullOrWhiteSpace(moduleName))
            throw new ArgumentException("ModuleName is required.", nameof(moduleName));

        if (string.IsNullOrWhiteSpace(taskType))
            throw new ArgumentException("TaskType is required.", nameof(taskType));

        if (string.IsNullOrWhiteSpace(providerName))
            throw new ArgumentException("ProviderName is required.", nameof(providerName));

        if (string.IsNullOrWhiteSpace(modelId))
            throw new ArgumentException("ModelId is required.", nameof(modelId));

        if (inputTokens < 0)
            throw new ArgumentOutOfRangeException(nameof(inputTokens), "InputTokens cannot be negative.");

        if (cachedInputTokens < 0)
            throw new ArgumentOutOfRangeException(nameof(cachedInputTokens), "CachedInputTokens cannot be negative.");

        if (outputTokens < 0)
            throw new ArgumentOutOfRangeException(nameof(outputTokens), "OutputTokens cannot be negative.");

        if (reasoningTokens < 0)
            throw new ArgumentOutOfRangeException(nameof(reasoningTokens), "ReasoningTokens cannot be negative.");

        if (retryAttempt < 0)
            throw new ArgumentOutOfRangeException(nameof(retryAttempt), "RetryAttempt cannot be negative.");

        if (estimatedCostUsd < 0m)
            throw new ArgumentOutOfRangeException(nameof(estimatedCostUsd), "EstimatedCostUsd cannot be negative.");

        if (estimatedCostInr < 0m)
            throw new ArgumentOutOfRangeException(nameof(estimatedCostInr), "EstimatedCostInr cannot be negative.");

        if (latencyMs < 0)
            throw new ArgumentOutOfRangeException(nameof(latencyMs), "LatencyMs cannot be negative.");

        return new AiUsageRecord
        {
            CorrelationId = correlationId.Trim(),
            TenantId = tenantId.Trim(),
            UserId = userId.Trim(),
            ModuleName = moduleName.Trim(),
            TaskType = taskType.Trim(),
            ProviderName = providerName.Trim(),
            ModelId = modelId.Trim(),
            PromptTemplateId = string.IsNullOrWhiteSpace(promptTemplateId) ? null : promptTemplateId.Trim(),
            PromptVersion = string.IsNullOrWhiteSpace(promptVersion) ? null : promptVersion.Trim(),
            InputTokens = inputTokens,
            CachedInputTokens = cachedInputTokens,
            OutputTokens = outputTokens,
            ReasoningTokens = reasoningTokens,
            RetryAttempt = retryAttempt,
            EstimatedCostUsd = estimatedCostUsd,
            EstimatedCostInr = estimatedCostInr,
            LatencyMs = latencyMs,
            CacheStatus = cacheStatus,
            Status = status,
            CreatedAt = createdAt
        };
    }
}
