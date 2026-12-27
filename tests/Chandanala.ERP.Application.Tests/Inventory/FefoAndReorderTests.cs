using Chandanala.ERP.Application.Inventory.Services;
using Chandanala.ERP.Domain.Operations.Entities;

namespace Chandanala.ERP.Application.Tests.Inventory;

public sealed class FefoAndReorderTests
{
    private static readonly DateOnly Today = new(2026, 12, 27);

    private static Batch CreateBatch(
        string batchNumber,
        DateOnly expiryDate,
        int quantity,
        bool isActive = true)
    {
        var batch = Batch.Create(
            medicineId: Guid.NewGuid(),
            batchNumber: batchNumber,
            expiryDate: expiryDate,
            purchaseRate: 10m,
            mrp: 15m,
            sellingPrice: 14m,
            gstPercentage: 12m,
            initialQuantity: quantity);

        if (!isActive)
        {
            typeof(Batch).GetProperty(nameof(Batch.IsActive))!
                .SetValue(batch, false);
        }

        return batch;
    }

    [Fact]
    public void SelectSellableBatches_ExcludesExpiredZeroStockAndInactive_AndOrdersEarliestFirst()
    {
        var expired = CreateBatch("B-EXP", Today.AddDays(-1), 50);
        var zeroStock = CreateBatch("B-ZERO", Today.AddDays(30), 0);
        var inactive = CreateBatch("B-INACT", Today.AddDays(20), 25, isActive: false);
        var validToday = CreateBatch("B-TODAY", Today, 10);
        var validLater = CreateBatch("B-LATER", Today.AddDays(60), 15);

        var result = FefoBatchSelector.SelectSellableBatches(
            [validLater, expired, inactive, zeroStock, validToday],
            Today);

        Assert.Equal(["B-TODAY", "B-LATER"], result.Select(b => b.BatchNumber).ToArray());
    }

    [Fact]
    public void SelectSellableBatches_TieBreaksDeterministicallyOnBatchNumberThenId()
    {
        var sharedExpiry = Today.AddDays(45);
        var b2 = CreateBatch("B-02", sharedExpiry, 10);
        var b1 = CreateBatch("B-01", sharedExpiry, 10);
        var b1Dup = CreateBatch("b-01", sharedExpiry, 10);

        var result = FefoBatchSelector.SelectSellableBatches([b2, b1, b1Dup], Today);

        Assert.Equal(3, result.Count);
        Assert.Equal("B-02", result[2].BatchNumber);
        Assert.True(result[0].Id.CompareTo(result[1].Id) < 0);
    }

    [Fact]
    public void AllocateFefo_SpansMultipleBatchesAndReportsShortage()
    {
        var expired = CreateBatch("B-EXP", Today.AddDays(-5), 100);
        var earliest = CreateBatch("B-01", Today.AddDays(10), 6);
        var middle = CreateBatch("B-02", Today.AddDays(30), 5);

        var result = FefoBatchSelector.AllocateFefo([middle, expired, earliest], requestedQuantity: 15, Today);

        Assert.False(result.IsFullyAllocated);
        Assert.Equal(11, result.TotalAllocated);
        Assert.Equal(4, result.ShortageQuantity);
        Assert.Equal(2, result.Allocations.Count);
        Assert.Equal(("B-01", 6), (result.Allocations[0].BatchNumber, result.Allocations[0].Quantity));
        Assert.Equal(("B-02", 5), (result.Allocations[1].BatchNumber, result.Allocations[1].Quantity));
    }

    [Fact]
    public void IsExpiredAndIsNearExpiry_RespectExactDateBoundaries()
    {
        var yesterday = CreateBatch("B-YEST", Today.AddDays(-1), 5);
        var today = CreateBatch("B-TODAY", Today, 5);
        var day90 = CreateBatch("B-90", Today.AddDays(90), 5);
        var day91 = CreateBatch("B-91", Today.AddDays(91), 5);

        Assert.True(FefoBatchSelector.IsExpired(yesterday, Today));
        Assert.False(FefoBatchSelector.IsNearExpiry(yesterday, Today));
        Assert.False(FefoBatchSelector.IsExpired(today, Today));
        Assert.True(FefoBatchSelector.IsNearExpiry(today, Today));
        Assert.True(FefoBatchSelector.IsNearExpiry(day90, Today));
        Assert.False(FefoBatchSelector.IsNearExpiry(day91, Today));
    }

    [Fact]
    public void ReorderPointEvaluator_ZeroStock_MarksOutOfStockAndSuggestsMaxStock()
    {
        var eval = ReorderPointEvaluator.Evaluate(availableQuantity: 0, reorderLevel: 20, minimumStock: 10, maximumStock: 100);

        Assert.True(eval.NeedsReorder);
        Assert.True(eval.IsOutOfStock);
        Assert.Equal(20, eval.Threshold);
        Assert.Equal(20, eval.ShortageQuantity);
        Assert.Equal(100, eval.SuggestedOrderQuantity);
        Assert.False(ReorderPointEvaluator.IsLowStock(0, 20, 10));
    }

    [Theory]
    [InlineData(20, true, 0, 80)]
    [InlineData(21, false, 0, 0)]
    [InlineData(19, true, 1, 81)]
    public void ReorderPointEvaluator_RespectsExactReorderLevelBoundary(
        int available,
        bool expectedNeedsReorder,
        int expectedShortage,
        int expectedSuggested)
    {
        var eval = ReorderPointEvaluator.Evaluate(available, reorderLevel: 20, minimumStock: 10, maximumStock: 100);

        Assert.Equal(expectedNeedsReorder, eval.NeedsReorder);
        Assert.Equal(expectedShortage, eval.ShortageQuantity);
        Assert.Equal(expectedSuggested, eval.SuggestedOrderQuantity);
    }

    [Fact]
    public void ReorderPointEvaluator_FallsBackToMinimumStockWhenReorderLevelIsZero()
    {
        var eval = ReorderPointEvaluator.Evaluate(availableQuantity: 5, reorderLevel: 0, minimumStock: 10, maximumStock: 0);

        Assert.True(eval.NeedsReorder);
        Assert.Equal(10, eval.Threshold);
        Assert.Equal(5, eval.ShortageQuantity);
        Assert.Equal(5, eval.SuggestedOrderQuantity);
        Assert.True(ReorderPointEvaluator.IsLowStock(5, 0, 10));
    }
}
