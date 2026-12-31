using Chandanala.ERP.Application.Inventory.Services;
using Chandanala.ERP.Domain.Operations.Entities;

namespace Chandanala.ERP.Application.Tests.Inventory;

public sealed class ExpiryBucketCalculatorTests
{
    [Fact]
    public void Summarize_IncludesUnassignedNullLocationBatches_AndBucketsCorrectly()
    {
        var today = new DateOnly(2026, 12, 31);
        var medId = Guid.NewGuid();
        var assignedLocation = Guid.NewGuid();

        var batches = new[]
        {
            Batch.Create(medId, "B-EXP", today.AddDays(-10), 10m, 15m, 14m, 12m, initialQuantity: 5, locationId: null),
            Batch.Create(medId, "B-0-30", today.AddDays(15), 10m, 15m, 14m, 12m, initialQuantity: 3, locationId: null),
            Batch.Create(medId, "B-31-60", today.AddDays(45), 10m, 15m, 14m, 12m, initialQuantity: 2, locationId: assignedLocation),
            Batch.Create(medId, "B-61-90", today.AddDays(90), 10m, 15m, 14m, 12m, initialQuantity: 4, locationId: null),
            Batch.Create(medId, "B-SAFE", today.AddDays(120), 10m, 15m, 14m, 12m, initialQuantity: 9, locationId: null),
            Batch.Create(medId, "B-ZERO", today.AddDays(-5), 10m, 15m, 14m, 12m, initialQuantity: 0, locationId: null)
        };

        var summary = ExpiryBucketCalculator.Summarize(batches, today);

        Assert.Equal(1, summary.ExpiredCount);
        Assert.Equal(1, summary.Days0To30Count);
        Assert.Equal(1, summary.Days31To60Count);
        Assert.Equal(1, summary.Days61To90Count);
        Assert.Equal(4, summary.TotalCount);
        Assert.Equal(3, summary.UnassignedLocationCount);
    }
}
