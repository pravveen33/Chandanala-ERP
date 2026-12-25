using Chandanala.ERP.Domain.AiFabric.Entities;
using Chandanala.ERP.Domain.AiFabric.Enums;

namespace Chandanala.ERP.Application.AiFabric;

public sealed record RecordAiUsageRequest(
    string CorrelationId,
    string TenantId,
    string UserId,
    string ModuleName,
    string TaskType,
    string ProviderName,
    string ModelId,
    int InputTokens,
    int CachedInputTokens,
    int OutputTokens,
    int ReasoningTokens,
    int RetryAttempt,
    decimal EstimatedCostUsd,
    decimal EstimatedCostInr,
    int LatencyMs,
    AiCacheStatus CacheStatus,
    AiUsageStatus Status,
    string? PromptTemplateId = null,
    string? PromptVersion = null);

public interface IAiUsageRecorder
{
    Task<AiUsageRecord> RecordAsync(RecordAiUsageRequest request, CancellationToken ct = default);
}

public sealed class AiUsageRecorder : IAiUsageRecorder
{
    private readonly IAiFabricDbContext _aiFabricDb;
    private readonly TimeProvider _timeProvider;

    public AiUsageRecorder(IAiFabricDbContext aiFabricDb, TimeProvider timeProvider)
    {
        _aiFabricDb = aiFabricDb ?? throw new ArgumentNullException(nameof(aiFabricDb));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<AiUsageRecord> RecordAsync(RecordAiUsageRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var record = AiUsageRecord.Create(
            correlationId: request.CorrelationId,
            tenantId: request.TenantId,
            userId: request.UserId,
            moduleName: request.ModuleName,
            taskType: request.TaskType,
            providerName: request.ProviderName,
            modelId: request.ModelId,
            inputTokens: request.InputTokens,
            cachedInputTokens: request.CachedInputTokens,
            outputTokens: request.OutputTokens,
            reasoningTokens: request.ReasoningTokens,
            retryAttempt: request.RetryAttempt,
            estimatedCostUsd: request.EstimatedCostUsd,
            estimatedCostInr: request.EstimatedCostInr,
            latencyMs: request.LatencyMs,
            cacheStatus: request.CacheStatus,
            status: request.Status,
            createdAt: _timeProvider.GetUtcNow(),
            promptTemplateId: request.PromptTemplateId,
            promptVersion: request.PromptVersion);

        _aiFabricDb.UsageRecords.Add(record);
        await _aiFabricDb.SaveChangesAsync(ct);

        return record;
    }
}
