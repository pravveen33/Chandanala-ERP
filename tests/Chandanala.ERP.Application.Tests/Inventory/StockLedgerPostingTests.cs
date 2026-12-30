using Chandanala.ERP.Application.Inventory.Services;
using Chandanala.ERP.Domain.Operations.Entities;
using ChandanalaCore.Inventory;

namespace Chandanala.ERP.Application.Tests.Inventory;

public sealed class StockLedgerPostingTests
{
    private static readonly DateTimeOffset FixedUtc = new(2026, 12, 30, 8, 30, 0, TimeSpan.Zero);

    private static Batch CreateBatch(string batchNumber, int qty, Guid? locationId = null) =>
        Batch.Create(
            medicineId: Guid.NewGuid(),
            batchNumber: batchNumber,
            expiryDate: new DateOnly(2028, 6, 30),
            purchaseRate: 10m,
            mrp: 20m,
            sellingPrice: 18m,
            gstPercentage: 12m,
            initialQuantity: qty,
            locationId: locationId);

    [Fact]
    public void CreateSaleEntry_EmitsNegativeDeltaAndRejectsZeroQuantityOrBlankReference()
    {
        var batch = CreateBatch("B-SALE-1", 50);

        var stripEntry = StockLedgerWriter.CreateSaleEntry(batch, 10, 10, isLooseUnit: false, "SINV-0001-2026/27", FixedUtc);
        Assert.Equal(-10, stripEntry.DeltaTablets);
        Assert.Equal(StockMovementType.SaleStrip, stripEntry.Type);
        Assert.Equal(batch.MedicineId, stripEntry.ProductId);
        Assert.Equal("SINV-0001-2026/27", stripEntry.ReferenceDocNo);

        var looseEntry = StockLedgerWriter.CreateSaleEntry(batch, 3, 10, isLooseUnit: true, "SINV-0002-2026/27", FixedUtc);
        Assert.Equal(-3, looseEntry.DeltaTablets);
        Assert.Equal(StockMovementType.SaleLooseTablet, looseEntry.Type);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            StockLedgerWriter.CreateSaleEntry(batch, 0, 10, false, "SINV-0003", FixedUtc));
        Assert.Throws<ArgumentException>(() =>
            StockLedgerWriter.CreateSaleEntry(batch, 2, 10, false, "   ", FixedUtc));
    }

    [Fact]
    public void TransferDispatchAndReceive_EmitTwoDistinctAppendOnlyEntriesWithOppositeSigns()
    {
        var godownId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var batch = CreateBatch("B-TRN-1", 100, godownId);
        var batches = new Dictionary<Guid, Batch> { [batch.Id] = batch };

        var transfer = StockTransfer.Create("TRN-0001", godownId, storeId);
        transfer.AddLine(batch.Id, 20);
        transfer.Dispatch(FixedUtc.UtcDateTime);

        var dispatchEntries = StockLedgerWriter.CreateTransferDispatchEntries(transfer, batches, FixedUtc);
        var outEntry = Assert.Single(dispatchEntries);
        Assert.Equal(-20, outEntry.DeltaTablets);
        Assert.Equal(StockMovementType.GodownTransfer, outEntry.Type);
        Assert.Contains($"|OUT|{godownId:N}", outEntry.ReferenceDocNo);

        transfer.MarkReceived(FixedUtc.AddHours(1).UtcDateTime);
        var receiveEntries = StockLedgerWriter.CreateTransferReceiveEntries(transfer, batches, FixedUtc.AddHours(1));
        var inEntry = Assert.Single(receiveEntries);
        Assert.Equal(20, inEntry.DeltaTablets);
        Assert.Equal(StockMovementType.GodownTransfer, inEntry.Type);
        Assert.Contains($"|IN|{storeId:N}", inEntry.ReferenceDocNo);

        // Append-only guarantee: distinct EntryIds, original outbound delta unchanged.
        Assert.NotEqual(outEntry.EntryId, inEntry.EntryId);
        Assert.Equal(-20, outEntry.DeltaTablets);
    }

    [Fact]
    public void StockCountVarianceEntries_EmitsSurplusAndShortage_AndSkipsZeroVariance()
    {
        var storeId = Guid.NewGuid();
        var surplusBatch = CreateBatch("B-SURP", 10, storeId);
        var shortageBatch = CreateBatch("B-SHORT", 10, storeId);
        var exactBatch = CreateBatch("B-EXACT", 10, storeId);
        var batches = new Dictionary<Guid, Batch>
        {
            [surplusBatch.Id] = surplusBatch,
            [shortageBatch.Id] = shortageBatch,
            [exactBatch.Id] = exactBatch
        };

        var count = StockCount.Create("CNT-0001", storeId);
        count.AddItem(surplusBatch.Id, systemQuantity: 10, countedQuantity: 13);
        count.AddItem(shortageBatch.Id, systemQuantity: 10, countedQuantity: 7);
        count.AddItem(exactBatch.Id, systemQuantity: 10, countedQuantity: 10);

        var entries = StockLedgerWriter.CreateStockCountVarianceEntries(count, batches, FixedUtc);
        Assert.Equal(2, entries.Count);

        var surplus = Assert.Single(entries, e => e.BatchNumber == "B-SURP");
        Assert.Equal(3, surplus.DeltaTablets);
        Assert.Equal(StockMovementType.ExchangeAdjust, surplus.Type);

        var shortage = Assert.Single(entries, e => e.BatchNumber == "B-SHORT");
        Assert.Equal(-3, shortage.DeltaTablets);
        Assert.Equal(StockMovementType.ShortageWriteOff, shortage.Type);
        Assert.DoesNotContain(entries, e => e.BatchNumber == "B-EXACT");
    }
}
