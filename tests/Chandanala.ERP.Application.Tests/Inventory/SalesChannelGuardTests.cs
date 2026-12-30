using Chandanala.ERP.Application.Inventory.Services;
using Chandanala.ERP.Domain.Medicines.Entities;
using Chandanala.ERP.Domain.Operations.Entities;

namespace Chandanala.ERP.Application.Tests.Inventory;

public sealed class SalesChannelGuardTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);

    private static Medicine CreateMed(string code, string name, bool retail, bool distribution)
    {
        var med = Medicine.Create(code, name, "Generic");
        med.UpdateChannels(retail, distribution);
        return med;
    }

    private static Batch CreateBatch(string batchNumber, DateOnly expiryDate, int quantity, Guid? locationId) =>
        Batch.Create(
            medicineId: Guid.NewGuid(),
            batchNumber: batchNumber,
            expiryDate: expiryDate,
            purchaseRate: 10m,
            mrp: 20m,
            sellingPrice: 18m,
            gstPercentage: 12m,
            initialQuantity: quantity,
            locationId: locationId);

    [Fact]
    public void FilterMedicinesForChannel_SeparatesRetailOnlyAndDistributionOnlySkus()
    {
        var both = CreateMed("MED-1", "Dolo 650", retail: true, distribution: true);
        var retailOnly = CreateMed("MED-2", "Counter Pack", retail: true, distribution: false);
        var distOnly = CreateMed("MED-3", "Bulk Shipper", retail: false, distribution: true);

        var retailList = SalesChannelGuard.FilterMedicinesForChannel([both, retailOnly, distOnly], isRetail: true);
        Assert.Equal(["MED-1", "MED-2"], retailList.Select(m => m.MedicineCode).ToArray());

        var distList = SalesChannelGuard.FilterMedicinesForChannel([both, retailOnly, distOnly], isRetail: false);
        Assert.Equal(["MED-1", "MED-3"], distList.Select(m => m.MedicineCode).ToArray());

        Assert.Throws<InvalidOperationException>(() =>
            SalesChannelGuard.EnsureMedicineAllowedForChannel(distOnly, isRetail: true));
        Assert.Throws<InvalidOperationException>(() =>
            SalesChannelGuard.EnsureMedicineAllowedForChannel(retailOnly, isRetail: false));
    }

    [Fact]
    public void SelectAndAllocateBatchesForChannel_EnforcesRetailLocationGuardWhileKeepingLegacyAndWholesaleIntact()
    {
        var retailStoreId = Guid.NewGuid();
        var godownId = Guid.NewGuid();
        var retailLocations = new HashSet<Guid> { retailStoreId };

        var godownEarliest = CreateBatch("B-GODOWN", Today.AddDays(5), 50, godownId);
        var legacyNull = CreateBatch("B-LEGACY", Today.AddDays(15), 4, locationId: null);
        var storeLater = CreateBatch("B-STORE", Today.AddDays(30), 6, retailStoreId);

        var retailBatches = SalesChannelGuard.SelectBatchesForChannel(
            [godownEarliest, legacyNull, storeLater],
            Today,
            isRetail: true,
            retailLocations);
        Assert.Equal(["B-LEGACY", "B-STORE"], retailBatches.Select(b => b.BatchNumber).ToArray());

        var retailAllocation = SalesChannelGuard.AllocateBatchesForChannel(
            [godownEarliest, legacyNull, storeLater],
            requestedQuantity: 15,
            Today,
            isRetail: true,
            retailLocations);
        Assert.False(retailAllocation.IsFullyAllocated);
        Assert.Equal(10, retailAllocation.TotalAllocated);
        Assert.Equal(5, retailAllocation.ShortageQuantity);
        Assert.DoesNotContain(retailAllocation.Allocations, a => a.BatchNumber == "B-GODOWN");

        var wholesaleBatches = SalesChannelGuard.SelectBatchesForChannel(
            [godownEarliest, legacyNull, storeLater],
            Today,
            isRetail: false,
            retailLocations);
        Assert.Equal(["B-GODOWN", "B-LEGACY", "B-STORE"], wholesaleBatches.Select(b => b.BatchNumber).ToArray());

        var wholesaleAllocation = SalesChannelGuard.AllocateBatchesForChannel(
            [godownEarliest, legacyNull, storeLater],
            requestedQuantity: 15,
            Today,
            isRetail: false,
            retailLocations);
        Assert.True(wholesaleAllocation.IsFullyAllocated);
        Assert.Equal("B-GODOWN", wholesaleAllocation.Allocations[0].BatchNumber);
    }
}
