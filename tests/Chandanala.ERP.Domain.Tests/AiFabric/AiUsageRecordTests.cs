using Chandanala.ERP.Domain.AiFabric.Entities;
using Chandanala.ERP.Domain.AiFabric.Enums;

namespace Chandanala.ERP.Domain.Tests.AiFabric;

public sealed class AiUsageRecordTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_RejectsNegativeTokenCounts()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AiUsageRecord.Create(
            "corr-1", "tenant-1", "user-1", "DocIntel", "Extract", "Gemini", "gemini-3.5-flash-lite",
            inputTokens: -1, cachedInputTokens: 0, outputTokens: 10, reasoningTokens: 0,
            retryAttempt: 0, estimatedCostUsd: 0.001m, estimatedCostInr: 0.08m, latencyMs: 100,
            AiCacheStatus.Miss, AiUsageStatus.Succeeded, FixedNow));

        Assert.Throws<ArgumentOutOfRangeException>(() => AiUsageRecord.Create(
            "corr-1", "tenant-1", "user-1", "DocIntel", "Extract", "Gemini", "gemini-3.5-flash-lite",
            inputTokens: 10, cachedInputTokens: 0, outputTokens: -5, reasoningTokens: 0,
            retryAttempt: 0, estimatedCostUsd: 0.001m, estimatedCostInr: 0.08m, latencyMs: 100,
            AiCacheStatus.Miss, AiUsageStatus.Succeeded, FixedNow));
    }

    [Fact]
    public void Create_RejectsNegativeCosts()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AiUsageRecord.Create(
            "corr-1", "tenant-1", "user-1", "DocIntel", "Extract", "Gemini", "gemini-3.5-flash-lite",
            inputTokens: 100, cachedInputTokens: 0, outputTokens: 50, reasoningTokens: 0,
            retryAttempt: 0, estimatedCostUsd: -0.01m, estimatedCostInr: 0m, latencyMs: 100,
            AiCacheStatus.Miss, AiUsageStatus.Succeeded, FixedNow));

        Assert.Throws<ArgumentOutOfRangeException>(() => AiUsageRecord.Create(
            "corr-1", "tenant-1", "user-1", "DocIntel", "Extract", "Gemini", "gemini-3.5-flash-lite",
            inputTokens: 100, cachedInputTokens: 0, outputTokens: 50, reasoningTokens: 0,
            retryAttempt: 0, estimatedCostUsd: 0.01m, estimatedCostInr: -1m, latencyMs: 100,
            AiCacheStatus.Miss, AiUsageStatus.Succeeded, FixedNow));
    }
}
