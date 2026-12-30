using Chandanala.ERP.Domain.Operations.Entities;
using ChandanalaCore.Inventory;

namespace Chandanala.ERP.Application.Inventory.Services;

/// <summary>
/// Deterministic, append-only helper for building <see cref="StockLedgerEntry"/> rows
/// across Sales, StockTransfer, and StockCount workflows without mutating existing rows.
/// Encodes direction and location ID inside <c>ReferenceDocNo</c> (max 80 chars) so
/// posting stays zero-migration against the existing <c>operations.stock_ledger_entries</c> schema.
/// </summary>
public static class StockLedgerWriter
{
    public const int MaxReferenceDocNoLength = 80;

    public static StockLedgerEntry CreateSaleEntry(
        Batch batch,
        int baseQuantitySold,
        int tabletsPerStrip,
        bool isLooseUnit,
        string invoiceNumber,
        DateTimeOffset utcNow)
    {
        ArgumentNullException.ThrowIfNull(batch);

        if (baseQuantitySold <= 0)
            throw new ArgumentOutOfRangeException(nameof(baseQuantitySold), baseQuantitySold, "Sold quantity must be greater than zero.");

        if (string.IsNullOrWhiteSpace(invoiceNumber))
            throw new ArgumentException("InvoiceNumber is required.", nameof(invoiceNumber));

        return StockLedgerEntry.Create(
            productId: batch.MedicineId,
            batchNumber: batch.BatchNumber,
            expiryDate: batch.ExpiryDate,
            tabletsPerStrip: Math.Max(1, tabletsPerStrip),
            deltaTablets: -baseQuantitySold,
            type: isLooseUnit ? StockMovementType.SaleLooseTablet : StockMovementType.SaleStrip,
            referenceDocNo: TruncateReference(invoiceNumber),
            createdAtUtc: utcNow);
    }

    public static IReadOnlyList<StockLedgerEntry> CreateTransferDispatchEntries(
        StockTransfer transfer,
        IReadOnlyDictionary<Guid, Batch> batchesById,
        DateTimeOffset utcNow)
    {
        ArgumentNullException.ThrowIfNull(transfer);
        ArgumentNullException.ThrowIfNull(batchesById);

        if (string.IsNullOrWhiteSpace(transfer.TransferNumber))
            throw new ArgumentException("TransferNumber is required.", nameof(transfer));

        var entries = new List<StockLedgerEntry>(transfer.Lines.Count);
        var refDoc = TruncateReference($"{transfer.TransferNumber}|OUT|{transfer.FromLocationId:N}");

        foreach (var line in transfer.Lines)
        {
            if (line.Quantity <= 0)
                throw new ArgumentOutOfRangeException(nameof(transfer), line.Quantity, "Transfer line quantity must be greater than zero.");

            if (!batchesById.TryGetValue(line.BatchId, out var batch))
                throw new InvalidOperationException($"Batch '{line.BatchId}' not found for transfer '{transfer.TransferNumber}'.");

            entries.Add(StockLedgerEntry.Create(
                productId: batch.MedicineId,
                batchNumber: batch.BatchNumber,
                expiryDate: batch.ExpiryDate,
                tabletsPerStrip: 1,
                deltaTablets: -line.Quantity,
                type: StockMovementType.GodownTransfer,
                referenceDocNo: refDoc,
                createdAtUtc: utcNow));
        }

        return entries;
    }

    public static IReadOnlyList<StockLedgerEntry> CreateTransferReceiveEntries(
        StockTransfer transfer,
        IReadOnlyDictionary<Guid, Batch> batchesById,
        DateTimeOffset utcNow)
    {
        ArgumentNullException.ThrowIfNull(transfer);
        ArgumentNullException.ThrowIfNull(batchesById);

        if (string.IsNullOrWhiteSpace(transfer.TransferNumber))
            throw new ArgumentException("TransferNumber is required.", nameof(transfer));

        var entries = new List<StockLedgerEntry>(transfer.Lines.Count);
        var refDoc = TruncateReference($"{transfer.TransferNumber}|IN|{transfer.ToLocationId:N}");

        foreach (var line in transfer.Lines)
        {
            if (line.ReceivedQuantity <= 0)
                continue;

            if (!batchesById.TryGetValue(line.BatchId, out var batch))
                throw new InvalidOperationException($"Batch '{line.BatchId}' not found for transfer '{transfer.TransferNumber}'.");

            entries.Add(StockLedgerEntry.Create(
                productId: batch.MedicineId,
                batchNumber: batch.BatchNumber,
                expiryDate: batch.ExpiryDate,
                tabletsPerStrip: 1,
                deltaTablets: line.ReceivedQuantity,
                type: StockMovementType.GodownTransfer,
                referenceDocNo: refDoc,
                createdAtUtc: utcNow));
        }

        return entries;
    }

    public static IReadOnlyList<StockLedgerEntry> CreateStockCountVarianceEntries(
        StockCount count,
        IReadOnlyDictionary<Guid, Batch> batchesById,
        DateTimeOffset utcNow)
    {
        ArgumentNullException.ThrowIfNull(count);
        ArgumentNullException.ThrowIfNull(batchesById);

        if (string.IsNullOrWhiteSpace(count.CountNumber))
            throw new ArgumentException("CountNumber is required.", nameof(count));

        var entries = new List<StockLedgerEntry>();
        var refDoc = TruncateReference($"{count.CountNumber}|ADJ|{count.LocationId:N}");

        foreach (var item in count.Items)
        {
            var variance = item.VarianceQuantity;
            if (variance == 0)
                continue;

            if (!batchesById.TryGetValue(item.BatchId, out var batch))
                throw new InvalidOperationException($"Batch '{item.BatchId}' not found for stock count '{count.CountNumber}'.");

            entries.Add(StockLedgerEntry.Create(
                productId: batch.MedicineId,
                batchNumber: batch.BatchNumber,
                expiryDate: batch.ExpiryDate,
                tabletsPerStrip: 1,
                deltaTablets: variance,
                type: variance > 0 ? StockMovementType.ExchangeAdjust : StockMovementType.ShortageWriteOff,
                referenceDocNo: refDoc,
                createdAtUtc: utcNow));
        }

        return entries;
    }

    private static string TruncateReference(string value)
    {
        var trimmed = value.Trim();
        return trimmed.Length <= MaxReferenceDocNoLength
            ? trimmed
            : trimmed[..MaxReferenceDocNoLength];
    }
}
