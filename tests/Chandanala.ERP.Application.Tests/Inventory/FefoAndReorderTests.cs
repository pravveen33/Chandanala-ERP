using Chandanala.ERP.Application.Compliance.Dispensing;
using Chandanala.ERP.Application.Inventory.Services;
using Chandanala.ERP.Domain.Compliance.Enums;
using Chandanala.ERP.Domain.Compliance.Security;
using Chandanala.ERP.Domain.Operations.Entities;

namespace Chandanala.ERP.Application.Tests.Inventory;

public sealed class FefoAndReorderTests
{
    private static readonly DateOnly Today = new(2026, 12, 27);

    private static Batch CreateBatch(
        string batchNumber,
        DateOnly expiryDate,
        int quantity,
        bool isActive = true,
        Guid? locationId = null)
    {
        var batch = Batch.Create(
            medicineId: Guid.NewGuid(),
            batchNumber: batchNumber,
            expiryDate: expiryDate,
            purchaseRate: 10m,
            mrp: 15m,
            sellingPrice: 14m,
            gstPercentage: 12m,
            initialQuantity: quantity,
            locationId: locationId);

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
    public void SelectRetailSellableBatches_SkipsGodownEvenWhenExpiringSooner_AndOrdersStoreBatchesFefo()
    {
        var retailStoreId = Guid.NewGuid();
        var godownId = Guid.NewGuid();
        var retailLocations = new HashSet<Guid> { retailStoreId };

        var godownEarliest = CreateBatch("B-GODOWN", Today.AddDays(5), 50, locationId: godownId);
        var storeLater = CreateBatch("B-STORE-2", Today.AddDays(60), 10, locationId: retailStoreId);
        var storeEarlier = CreateBatch("B-STORE-1", Today.AddDays(20), 10, locationId: retailStoreId);

        var retail = FefoBatchSelector.SelectRetailSellableBatches(
            [godownEarliest, storeLater, storeEarlier],
            Today,
            retailLocations);

        Assert.Equal(["B-STORE-1", "B-STORE-2"], retail.Select(b => b.BatchNumber).ToArray());

        // Wholesale / non-retail selection keeps access to godown batches in strict FEFO order.
        var allSellable = FefoBatchSelector.SelectSellableBatches(
            [godownEarliest, storeLater, storeEarlier],
            Today);

        Assert.Equal(["B-GODOWN", "B-STORE-1", "B-STORE-2"], allSellable.Select(b => b.BatchNumber).ToArray());
    }

    [Fact]
    public void AllocateRetailFefo_ReportsShortageRatherThanConsumingGodownStock()
    {
        var retailStoreId = Guid.NewGuid();
        var godownId = Guid.NewGuid();
        var retailLocations = new HashSet<Guid> { retailStoreId };

        var godown = CreateBatch("B-GODOWN", Today.AddDays(10), 100, locationId: godownId);
        var store = CreateBatch("B-STORE", Today.AddDays(30), 6, locationId: retailStoreId);

        var result = FefoBatchSelector.AllocateRetailFefo([godown, store], requestedQuantity: 10, Today, retailLocations);

        Assert.False(result.IsFullyAllocated);
        Assert.Equal(6, result.TotalAllocated);
        Assert.Equal(4, result.ShortageQuantity);
        Assert.Single(result.Allocations);
        Assert.Equal("B-STORE", result.Allocations[0].BatchNumber);
    }

    [Fact]
    public void SelectRetailSellableBatches_LegacyNullLocationId_EligibleByDefaultAndExcludedWhenStrict()
    {
        var retailStoreId = Guid.NewGuid();
        var godownId = Guid.NewGuid();
        var retailLocations = new HashSet<Guid> { retailStoreId };

        var legacyNull = CreateBatch("B-LEGACY", Today.AddDays(15), 8, locationId: null);
        var store = CreateBatch("B-STORE", Today.AddDays(30), 10, locationId: retailStoreId);
        var godown = CreateBatch("B-GODOWN", Today.AddDays(5), 20, locationId: godownId);

        var defaultResult = FefoBatchSelector.SelectRetailSellableBatches(
            [godown, store, legacyNull],
            Today,
            retailLocations);
        Assert.Equal(["B-LEGACY", "B-STORE"], defaultResult.Select(b => b.BatchNumber).ToArray());

        var strictResult = FefoBatchSelector.SelectRetailSellableBatches(
            [godown, store, legacyNull],
            Today,
            retailLocations,
            includeUnassignedLegacyBatches: false);
        Assert.Equal(["B-STORE"], strictResult.Select(b => b.BatchNumber).ToArray());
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

    [Fact]
    public void Batch_ReservedQuantityAndStatus_ControlEligibleQuantityAndRejectInvalidOps()
    {
        var batch = CreateBatch("B-RES", Today.AddDays(60), 20);

        Assert.Equal(20, batch.EligibleQuantity);
        batch.Reserve(8);
        Assert.Equal(8, batch.ReservedQuantity);
        Assert.Equal(12, batch.EligibleQuantity);

        Assert.Throws<ArgumentOutOfRangeException>(() => batch.Reserve(0));
        Assert.Throws<InvalidOperationException>(() => batch.Reserve(13));
        Assert.Throws<ArgumentOutOfRangeException>(() => batch.ReleaseReservation(0));
        Assert.Throws<InvalidOperationException>(() => batch.ReleaseReservation(9));

        batch.ReleaseReservation(3);
        Assert.Equal(5, batch.ReservedQuantity);
        Assert.Equal(15, batch.EligibleQuantity);

        var eval = ReorderPointEvaluator.Evaluate(batch.EligibleQuantity, reorderLevel: 16, minimumStock: 10, maximumStock: 50);
        Assert.True(eval.NeedsReorder);
        Assert.Equal(1, eval.ShortageQuantity);

        batch.SetStatus(BatchStatus.Quarantined, "Visual damage");
        Assert.Equal(0, batch.EligibleQuantity);
        Assert.Throws<InvalidOperationException>(() => batch.Reserve(1));
    }

    [Fact]
    public void FefoAndDispensingValidation_BlockQuarantinedRecalledAndBlockedBatches()
    {
        var active = CreateBatch("B-ACT", Today.AddDays(90), 10);
        var quarantined = CreateBatch("B-QUAR", Today.AddDays(10), 10);
        quarantined.SetStatus(BatchStatus.Quarantined, "Hold");
        var recalled = CreateBatch("B-REC", Today.AddDays(20), 10);
        recalled.SetStatus(BatchStatus.Recalled, "Manufacturer recall");
        var blocked = CreateBatch("B-BLK", Today.AddDays(30), 10);
        blocked.SetStatus(BatchStatus.Blocked, "QA hold");

        var sellable = FefoBatchSelector.SelectSellableBatches([quarantined, recalled, blocked, active], Today);
        Assert.Equal(["B-ACT"], sellable.Select(b => b.BatchNumber).ToArray());

        var validator = new DispensingValidationService();
        AssertBlocked(validator, BatchStatus.Quarantined, DispensingValidationService.FailureCodes.BatchQuarantined);
        AssertBlocked(validator, BatchStatus.Recalled, DispensingValidationService.FailureCodes.BatchRecalled);
        AssertBlocked(validator, BatchStatus.Blocked, DispensingValidationService.FailureCodes.BatchBlocked);
    }

    private static void AssertBlocked(DispensingValidationService validator, BatchStatus status, string expectedCode)
    {
        var result = validator.Validate(new DispensingValidationRequest(
            ActorRole: PharmacyRoles.RegisteredPharmacist,
            HasActiveStoreLicence: true,
            CartLines:
            [
                new DispensingCartLine(
                    Guid.NewGuid(), "Test Med", RegulatoryScheduleType.None, ControlledSubstanceType.None,
                    RequiresPrescription: false, PharmacistValidationRequired: false,
                    ClassificationVerificationStatus: RuleApprovalStatus.Verified,
                    RequestedQuantity: 1, BatchAvailableQuantity: 10,
                    BatchExpiryDate: Today.AddDays(60), AsOfDate: Today,
                    BatchStatus: status)
            ],
            Prescription: null,
            HasPharmacistApproval: true));

        Assert.False(result.IsAllowed);
        Assert.Contains(expectedCode, result.FailureCodes);
    }
}
