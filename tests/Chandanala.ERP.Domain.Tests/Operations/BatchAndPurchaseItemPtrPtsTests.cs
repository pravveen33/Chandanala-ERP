using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Domain.Procurement.Entities;

namespace Chandanala.ERP.Domain.Tests.Operations;

public sealed class BatchAndPurchaseItemPtrPtsTests
{
    [Fact]
    public void PurchaseItem_Create_PersistsPtrAndPtsWhenProvided()
    {
        var item = PurchaseItem.Create(
            purchaseId: Guid.NewGuid(),
            medicineId: Guid.NewGuid(),
            batchNumber: "B-PTR-01",
            manufactureDate: new DateOnly(2026, 1, 1),
            expiryDate: new DateOnly(2028, 1, 1),
            purchaseRate: 80.50m,
            mrp: 120.00m,
            sellingPrice: 110.00m,
            gstPercentage: 12m,
            quantity: 10,
            freeQuantity: 0,
            discountPercentage: 0m,
            lineTotal: 805.00m,
            ptr: 95.25m,
            pts: 88.40m);

        Assert.Equal(95.25m, item.Ptr);
        Assert.Equal(88.40m, item.Pts);
        Assert.Equal(110.00m, item.SellingPrice);
    }

    [Fact]
    public void PurchaseItem_Create_AllowsNullPtrAndPtsForBackwardCompatibility()
    {
        var item = PurchaseItem.Create(
            purchaseId: Guid.NewGuid(),
            medicineId: Guid.NewGuid(),
            batchNumber: "B-LEG-01",
            manufactureDate: null,
            expiryDate: new DateOnly(2028, 1, 1),
            purchaseRate: 50.00m,
            mrp: 75.00m,
            sellingPrice: 70.00m,
            gstPercentage: 12m,
            quantity: 5,
            freeQuantity: 0,
            discountPercentage: 0m,
            lineTotal: 250.00m);

        Assert.Null(item.Ptr);
        Assert.Null(item.Pts);
        Assert.Equal(70.00m, item.SellingPrice);
    }

    [Fact]
    public void Batch_CreateAndUpdatePrices_PersistAndPreserveNullablePtrAndPts()
    {
        var batch = Batch.Create(
            medicineId: Guid.NewGuid(),
            batchNumber: "BAT-PTR-01",
            expiryDate: new DateOnly(2028, 6, 1),
            purchaseRate: 100.00m,
            mrp: 150.00m,
            sellingPrice: 140.00m,
            gstPercentage: 12m,
            initialQuantity: 20,
            ptr: 118.50m,
            pts: 109.75m);

        Assert.Equal(118.50m, batch.Ptr);
        Assert.Equal(109.75m, batch.Pts);
        Assert.Equal(140.00m, batch.SellingPrice);

        batch.UpdatePrices(102.00m, 155.00m, 145.00m, 12m);
        Assert.Null(batch.Ptr);
        Assert.Null(batch.Pts);
        Assert.Equal(145.00m, batch.SellingPrice);

        batch.UpdatePrices(105.00m, 160.00m, 148.00m, 12m, ptr: 125.00m, pts: 115.00m);
        Assert.Equal(125.00m, batch.Ptr);
        Assert.Equal(115.00m, batch.Pts);
    }
}
