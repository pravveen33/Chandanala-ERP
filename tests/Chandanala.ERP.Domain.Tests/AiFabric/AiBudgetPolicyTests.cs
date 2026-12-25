using Chandanala.ERP.Domain.AiFabric.Entities;
using Chandanala.ERP.Domain.AiFabric.Enums;

namespace Chandanala.ERP.Domain.Tests.AiFabric;

public sealed class AiBudgetPolicyTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void Create_RejectsInvalidAlertThresholdPct(int alertThresholdPct)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AiBudgetPolicy.Create(
            AiBudgetScope.Daily,
            "tenant-1",
            maxTokens: 100_000,
            maxCostUsd: 5m,
            maxRetries: 2,
            alertThresholdPct: alertThresholdPct,
            actionOnExceed: AiBudgetAction.Block));
    }

    [Fact]
    public void Create_RejectsNegativeMaxRetries()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AiBudgetPolicy.Create(
            AiBudgetScope.Daily,
            "tenant-1",
            maxTokens: 100_000,
            maxCostUsd: 5m,
            maxRetries: -1,
            alertThresholdPct: 80,
            actionOnExceed: AiBudgetAction.Block));
    }
}
