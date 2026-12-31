using Chandanala.ERP.Application.Mdm;
using Chandanala.ERP.Domain.Medicines.Entities;
using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Domain.Procurement.Entities;
using ChandanalaCore.Inventory;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Chandanala.ERP.Infrastructure.Persistence.Mdm;

/// <summary>
/// PostgreSQL implementation of <see cref="IRaintechOperationalPromotionStore"/> backed by
/// <see cref="CatalogDbContext"/>, <see cref="ProcurementDbContext"/>, <see cref="OperationsDbContext"/>,
/// and <see cref="IMdmIngestionStateStore"/>.
/// Strictly idempotent and append-only for <c>operations.stock_ledger_entries</c>.
/// </summary>
public sealed class PostgresRaintechOperationalPromotionStore : IRaintechOperationalPromotionStore
{
    private readonly CatalogDbContext _catalogDb;
    private readonly ProcurementDbContext _procurementDb;
    private readonly OperationsDbContext _operationsDb;
    private readonly IMdmIngestionStateStore _mdmStateStore;

    public PostgresRaintechOperationalPromotionStore(
        CatalogDbContext catalogDb,
        ProcurementDbContext procurementDb,
        OperationsDbContext operationsDb,
        IMdmIngestionStateStore mdmStateStore)
    {
        ArgumentNullException.ThrowIfNull(catalogDb);
        ArgumentNullException.ThrowIfNull(procurementDb);
        ArgumentNullException.ThrowIfNull(operationsDb);
        ArgumentNullException.ThrowIfNull(mdmStateStore);

        _catalogDb = catalogDb;
        _procurementDb = procurementDb;
        _operationsDb = operationsDb;
        _mdmStateStore = mdmStateStore;
    }

    public bool SupplierExists(string supplierCode)
    {
        if (string.IsNullOrWhiteSpace(supplierCode))
            return false;

        var normalized = supplierCode.Trim();
        return _procurementDb.Suppliers.Local.Any(s => string.Equals(s.SupplierCode, normalized, StringComparison.OrdinalIgnoreCase)) ||
               _procurementDb.Suppliers.AsNoTracking().Any(s => s.SupplierCode == normalized);
    }

    public void AddSupplier(RaintechSupplierPromotion supplier)
    {
        ArgumentNullException.ThrowIfNull(supplier);
        if (SupplierExists(supplier.SupplierCode))
            return;

        var entity = Supplier.Create(
            supplierCode: supplier.SupplierCode,
            supplierName: supplier.SupplierName);

        var entry = _procurementDb.Entry(entity);
        entry.Property(x => x.Id).CurrentValue = supplier.Id;

        _procurementDb.Suppliers.Add(entity);
        TrySaveIgnoringUniqueViolation(_procurementDb, entity);
    }

    public bool MedicineExists(string medicineCode)
    {
        if (string.IsNullOrWhiteSpace(medicineCode))
            return false;

        var normalized = medicineCode.Trim();
        return _catalogDb.Medicines.Local.Any(m => string.Equals(m.MedicineCode, normalized, StringComparison.OrdinalIgnoreCase)) ||
               _catalogDb.Medicines.AsNoTracking().Any(m => m.MedicineCode == normalized);
    }

    public void AddMedicine(RaintechMedicinePromotion medicine)
    {
        ArgumentNullException.ThrowIfNull(medicine);
        if (MedicineExists(medicine.MedicineCode))
            return;

        var entity = Medicine.Create(
            medicineCode: medicine.MedicineCode,
            brandName: medicine.BrandName,
            genericName: medicine.GenericName);

        var entry = _catalogDb.Entry(entity);
        entry.Property(x => x.Id).CurrentValue = medicine.Id;

        if (medicine.IsAmbiguous)
        {
            // Keep quarantined/ambiguous legacy products inactive in Draft status until manually reviewed.
            entry.Property(x => x.Status).CurrentValue = ProductStatus.Draft;
            entry.Property(x => x.IsActive).CurrentValue = false;
        }

        _catalogDb.Medicines.Add(entity);
        TrySaveIgnoringUniqueViolation(_catalogDb, entity);
    }

    public bool PurchaseExists(string purchaseNumber)
    {
        if (string.IsNullOrWhiteSpace(purchaseNumber))
            return false;

        var normalized = purchaseNumber.Trim();
        return _procurementDb.Purchases.Local.Any(p => string.Equals(p.PurchaseNumber, normalized, StringComparison.OrdinalIgnoreCase)) ||
               _procurementDb.Purchases.AsNoTracking().Any(p => p.PurchaseNumber == normalized);
    }

    public void AddPurchase(RaintechPurchasePromotion purchase, IReadOnlyList<RaintechPurchaseItemPromotion> items)
    {
        ArgumentNullException.ThrowIfNull(purchase);
        ArgumentNullException.ThrowIfNull(items);
        if (PurchaseExists(purchase.PurchaseNumber))
            return;

        var header = Purchase.Create(
            purchaseNumber: purchase.PurchaseNumber,
            supplierId: purchase.SupplierId,
            invoiceNumber: purchase.InvoiceNumber,
            invoiceDate: purchase.InvoiceDate,
            purchaseDate: purchase.PurchaseDate,
            subtotal: purchase.Subtotal,
            discountAmount: purchase.DiscountAmount,
            gstAmount: purchase.GstAmount,
            otherCharges: purchase.OtherCharges,
            roundOff: purchase.RoundOff,
            grandTotal: purchase.GrandTotal,
            remarks: $"Promoted from Raintech {purchase.FiscalYear}");

        _procurementDb.Entry(header).Property(x => x.Id).CurrentValue = purchase.Id;
        _procurementDb.Purchases.Add(header);

        var addedEntities = new List<object>(items.Count + 1) { header };
        foreach (var item in items)
        {
            var line = PurchaseItem.Create(
                purchaseId: purchase.Id,
                medicineId: item.MedicineId,
                batchNumber: item.BatchNumber,
                manufactureDate: item.ManufactureDate,
                expiryDate: item.ExpiryDate,
                purchaseRate: item.PurchaseRate,
                mrp: item.Mrp,
                sellingPrice: item.SellingPrice,
                gstPercentage: item.GstPercentage,
                quantity: item.Quantity,
                freeQuantity: item.FreeQuantity,
                discountPercentage: item.DiscountPercentage,
                lineTotal: item.LineTotal,
                ptr: item.Ptr,
                pts: item.Pts);

            _procurementDb.Entry(line).Property(x => x.Id).CurrentValue = item.Id;
            _procurementDb.PurchaseItems.Add(line);
            addedEntities.Add(line);
        }

        TrySaveIgnoringUniqueViolation(_procurementDb, addedEntities);
    }

    public void UpsertBatchReceipt(
        Guid medicineId,
        string batchNumber,
        DateOnly? manufactureDate,
        DateOnly expiryDate,
        decimal purchaseRate,
        decimal mrp,
        decimal sellingPrice,
        decimal gstPercentage,
        int receivedQuantity,
        Guid purchaseId)
    {
        if (receivedQuantity <= 0 || string.IsNullOrWhiteSpace(batchNumber))
            return;

        var normalizedBatch = batchNumber.Trim();
        var existing = _operationsDb.Batches.Local.FirstOrDefault(b =>
                           b.MedicineId == medicineId &&
                           string.Equals(b.BatchNumber, normalizedBatch, StringComparison.OrdinalIgnoreCase)) ??
                       _operationsDb.Batches.FirstOrDefault(b =>
                           b.MedicineId == medicineId && b.BatchNumber == normalizedBatch);

        if (existing is not null)
        {
            existing.ReceiveStock(receivedQuantity);
            existing.UpdatePrices(purchaseRate, mrp, sellingPrice, gstPercentage, existing.Ptr, existing.Pts);
            _operationsDb.SaveChanges();
            return;
        }

        var created = Batch.Create(
            medicineId: medicineId,
            batchNumber: normalizedBatch,
            expiryDate: expiryDate,
            purchaseRate: purchaseRate,
            mrp: mrp,
            sellingPrice: sellingPrice,
            gstPercentage: gstPercentage,
            initialQuantity: receivedQuantity,
            manufactureDate: manufactureDate,
            purchaseId: purchaseId,
            locationId: null,
            ptr: null,
            pts: null);

        _operationsDb.Batches.Add(created);
        TrySaveIgnoringUniqueViolation(_operationsDb, created);
    }

    public bool StockLedgerEntryExists(
        Guid productId,
        string batchNumber,
        string referenceDocNo,
        StockMovementType type)
    {
        if (productId == Guid.Empty ||
            string.IsNullOrWhiteSpace(batchNumber) ||
            string.IsNullOrWhiteSpace(referenceDocNo))
        {
            return false;
        }

        var normBatch = batchNumber.Trim();
        var normRef = referenceDocNo.Trim();

        return _operationsDb.StockLedgerEntries.Local.Any(e =>
                   e.ProductId == productId &&
                   string.Equals(e.BatchNumber, normBatch, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(e.ReferenceDocNo, normRef, StringComparison.OrdinalIgnoreCase) &&
                   e.Type == type) ||
               _operationsDb.StockLedgerEntries.AsNoTracking().Any(e =>
                   e.ProductId == productId &&
                   e.BatchNumber == normBatch &&
                   e.ReferenceDocNo == normRef &&
                   e.Type == type);
    }

    public void AddStockLedgerEntry(RaintechStockLedgerPromotion entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (StockLedgerEntryExists(entry.ProductId, entry.BatchNumber, entry.ReferenceDocNo, entry.Type))
            return;

        var entity = StockLedgerEntry.Create(
            productId: entry.ProductId,
            batchNumber: entry.BatchNumber,
            expiryDate: entry.ExpiryDate,
            tabletsPerStrip: entry.TabletsPerStrip,
            deltaTablets: entry.DeltaTablets,
            type: entry.Type,
            referenceDocNo: entry.ReferenceDocNo,
            createdAtUtc: entry.CreatedAtUtc,
            entryId: entry.EntryId);

        _operationsDb.StockLedgerEntries.Add(entity);
        TrySaveIgnoringUniqueViolation(_operationsDb, entity);
    }

    public void RecordException(ReconciliationExceptionEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        _mdmStateStore.TryAddException(entry);
    }

    private static void TrySaveIgnoringUniqueViolation(DbContext dbContext, object entity)
    {
        try
        {
            dbContext.SaveChanges();
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            dbContext.Entry(entity).State = EntityState.Detached;
        }
    }

    private static void TrySaveIgnoringUniqueViolation(DbContext dbContext, IEnumerable<object> entities)
    {
        try
        {
            dbContext.SaveChanges();
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            foreach (var entity in entities)
            {
                dbContext.Entry(entity).State = EntityState.Detached;
            }
        }
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException pg &&
        string.Equals(pg.SqlState, PostgresErrorCodes.UniqueViolation, StringComparison.Ordinal);
}
