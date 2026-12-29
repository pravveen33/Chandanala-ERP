using Chandanala.ERP.Application.Inventory.Services;

namespace Chandanala.ERP.Application.Tests.Inventory;

public sealed class NearExpiryReturnDraftServiceTests
{
    private static readonly DateTimeOffset FixedUtc = new(2026, 12, 29, 4, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly AsOfDate = DateOnly.FromDateTime(FixedUtc.UtcDateTime);

    [Theory]
    [InlineData(-5, ExpiryRiskBucket.Expired)]
    [InlineData(0, ExpiryRiskBucket.Expired)]
    [InlineData(1, ExpiryRiskBucket.Days0To30)]
    [InlineData(30, ExpiryRiskBucket.Days0To30)]
    [InlineData(31, ExpiryRiskBucket.Days31To60)]
    [InlineData(60, ExpiryRiskBucket.Days31To60)]
    [InlineData(61, ExpiryRiskBucket.Days61To90)]
    [InlineData(90, ExpiryRiskBucket.Days61To90)]
    [InlineData(91, ExpiryRiskBucket.Safe)]
    public void ClassifyBucket_BoundaryDates_ReturnsExactBucket(int daysOffset, ExpiryRiskBucket expected)
    {
        var service = new NearExpiryReturnDraftService(new FakeTimeProvider(FixedUtc));
        var actual = service.ClassifyBucket(AsOfDate.AddDays(daysOffset), AsOfDate);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void GenerateReport_MixedStripsAndLooseTablets_ComputesExactCostAndExcludesZeroStock()
    {
        var supplierId = Guid.NewGuid();
        var prodId = Guid.NewGuid();
        var service = new NearExpiryReturnDraftService(new FakeTimeProvider(FixedUtc));

        var batches = new[]
        {
            // 2 strips + 5 loose tablets at 10/strip = 25 tablets @ Rs 100/strip => Rs 250.00
            new NearExpiryBatchInput(prodId, "Dolo 650", "B-01", AsOfDate.AddDays(20), supplierId, 10, 2, 5, 100.00m),
            // 0 strips + 14 loose tablets at 10/strip => normalized 1 strip + 4 loose = 14 tablets @ Rs 75/strip => Rs 105.00
            new NearExpiryBatchInput(prodId, "Pantocid 40", "B-02", AsOfDate.AddDays(25), supplierId, 10, 0, 14, 75.00m),
            // Zero stock — must be excluded
            new NearExpiryBatchInput(prodId, "Zero Stock", "B-ZERO", AsOfDate.AddDays(10), supplierId, 10, 0, 0, 50.00m)
        };

        var report = service.GenerateReport(batches);

        Assert.Equal(2, report.Snapshots.Count);
        Assert.DoesNotContain(report.Snapshots, s => s.BatchNumber == "B-ZERO");

        var b1 = report.Snapshots.Single(s => s.BatchNumber == "B-01");
        Assert.Equal(2, b1.FullStrips);
        Assert.Equal(5, b1.LooseTablets);
        Assert.Equal(25, b1.TotalTablets);
        Assert.Equal(250.00m, b1.EstimatedCostValue);

        var b2 = report.Snapshots.Single(s => s.BatchNumber == "B-02");
        Assert.Equal(1, b2.FullStrips);
        Assert.Equal(4, b2.LooseTablets);
        Assert.Equal(14, b2.TotalTablets);
        Assert.Equal(105.00m, b2.EstimatedCostValue);

        var proposal = Assert.Single(report.ReturnProposals);
        Assert.Equal(355.00m, proposal.TotalEstimatedCredit);
        Assert.True(proposal.RequiresManualApproval);
    }

    [Fact]
    public void GenerateReport_GroupsBySupplierAndBucket_AndSeparatesExpiredIntoQuarantine()
    {
        var supA = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var supB = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var prod1 = Guid.NewGuid();
        var service = new NearExpiryReturnDraftService(new FakeTimeProvider(FixedUtc));

        var batches = new[]
        {
            new NearExpiryBatchInput(prod1, "Med Expired", "EXP-0", AsOfDate, supA, 10, 1, 0, 100m),
            new NearExpiryBatchInput(prod1, "Med Expired Old", "EXP-1", AsOfDate.AddDays(-10), supB, 10, 2, 0, 50m),
            new NearExpiryBatchInput(prod1, "Med 30 A", "D30-A", AsOfDate.AddDays(15), supA, 10, 1, 0, 80m),
            new NearExpiryBatchInput(prod1, "Med 60 A", "D60-A", AsOfDate.AddDays(45), supA, 10, 2, 0, 60m),
            new NearExpiryBatchInput(prod1, "Med 90 B", "D90-B", AsOfDate.AddDays(90), supB, 10, 3, 0, 40m),
            new NearExpiryBatchInput(prod1, "Med Safe", "SAFE-1", AsOfDate.AddDays(91), supA, 10, 5, 0, 100m)
        };

        var report = service.GenerateReport(batches);

        // Expired stock strictly isolated in QuarantineWriteOff
        Assert.Equal(2, report.QuarantineWriteOff.Count);
        Assert.All(report.QuarantineWriteOff, q => Assert.Equal(ExpiryRiskBucket.Expired, q.Bucket));

        // Proposals only contain Days0To30, Days31To60, Days61To90 — never Expired or Safe
        Assert.Equal(3, report.ReturnProposals.Count);
        Assert.All(report.ReturnProposals, p =>
        {
            Assert.True(p.RequiresManualApproval);
            Assert.NotEqual(ExpiryRiskBucket.Expired, p.Bucket);
            Assert.NotEqual(ExpiryRiskBucket.Safe, p.Bucket);
            Assert.Equal(FixedUtc, p.CreatedAtUtc);
        });

        Assert.Contains(report.ReturnProposals, p => p.SupplierId == supA && p.Bucket == ExpiryRiskBucket.Days0To30 && p.TotalEstimatedCredit == 80m);
        Assert.Contains(report.ReturnProposals, p => p.SupplierId == supA && p.Bucket == ExpiryRiskBucket.Days31To60 && p.TotalEstimatedCredit == 120m);
        Assert.Contains(report.ReturnProposals, p => p.SupplierId == supB && p.Bucket == ExpiryRiskBucket.Days61To90 && p.TotalEstimatedCredit == 120m);
    }

    [Fact]
    public void GenerateReport_RepeatedRunsWithSameUtcDateAndSnapshot_ProducesIdenticalProposalIds()
    {
        var supId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var prodId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var service = new NearExpiryReturnDraftService(new FakeTimeProvider(FixedUtc));

        var batch1 = new NearExpiryBatchInput(prodId, "Amoxyclav 625", "B-10", AsOfDate.AddDays(12), supId, 10, 2, 0, 150m);
        var batch2 = new NearExpiryBatchInput(prodId, "Amoxyclav 625", "B-11", AsOfDate.AddDays(28), supId, 10, 1, 5, 150m);

        var first = service.GenerateReport([batch1, batch2]);
        var second = service.GenerateReport([batch2, batch1]); // reversed input order

        Assert.Equal(first.ReturnProposals.Count, second.ReturnProposals.Count);
        Assert.Equal(first.ReturnProposals[0].ProposalId, second.ReturnProposals[0].ProposalId);
        Assert.Equal(first.ReturnProposals[0].TotalEstimatedCredit, second.ReturnProposals[0].TotalEstimatedCredit);
        Assert.Equal(first.Snapshots.Count, second.Snapshots.Count);
    }

    private sealed class FakeTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _utcNow;

        public FakeTimeProvider(DateTimeOffset utcNow)
        {
            _utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
