using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Administration.Entities;
using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Domain.Operations.Services;
using Chandanala.ERP.Domain.Procurement.Entities;
using Chandanala.ERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Web.Services;

public class PurchaseService
{
    private const string ModuleName = "Purchase GRN";
    private readonly ProcurementDbContext procurementDb;
    private readonly OperationsDbContext operationsDb;
    private readonly ICatalogDbContext catalogDb;
    private readonly ICoreDbContext coreDb;
    private readonly ILogger<PurchaseService> logger;
    public PurchaseService(
        ProcurementDbContext procurementDb,
        OperationsDbContext operationsDb,
        ICatalogDbContext catalogDb,
        ICoreDbContext coreDb,
        ILogger<PurchaseService> logger)
    {
        this.procurementDb = procurementDb;
        this.operationsDb = operationsDb;
        this.catalogDb = catalogDb;
        this.coreDb = coreDb;
        this.logger = logger;
    }
    public async Task<List<PurchaseListItem>> GetAllAsync(CancellationToken ct = default)
    {
        try
        {
            return await BuildListQuery()
                .OrderByDescending(p => p.PurchaseDate)
                .ThenByDescending(p => p.PurchaseNumber)
                .ToListAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load purchases");
            throw new PurchaseServiceException("Could not load purchases. Please refresh the page.", ex);
        }
    }
    public async Task<PurchaseDetails?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        try
        {
            var purchase = await procurementDb.Purchases
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == id, ct);
            if (purchase is null)
            {
                return null;
            }
            var items = await procurementDb.PurchaseItems
                .AsNoTracking()
                .Where(i => i.PurchaseId == id)
                .OrderBy(i => i.BatchNumber)
                .ToListAsync(ct);
            return new PurchaseDetails(purchase, items);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load purchase {PurchaseId}", id);
            throw new PurchaseServiceException("Could not load this purchase. Please try again.", ex);
        }
    }
    public async Task<List<PurchaseListItem>> SearchAsync(string? searchText, CancellationToken ct = default)
    {
        try
        {
            var query = BuildListQuery();
            if (!string.IsNullOrWhiteSpace(searchText))
            {
                var term = searchText.Trim().ToLower();
                query = query.Where(p =>
                    p.PurchaseNumber.ToLower().Contains(term) ||
                    p.InvoiceNumber.ToLower().Contains(term) ||
                    p.SupplierName.ToLower().Contains(term) ||
                    p.Status.ToLower().Contains(term));
            }
            return await query
                .OrderByDescending(p => p.PurchaseDate)
                .ThenByDescending(p => p.PurchaseNumber)
                .ToListAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to search purchases with text {SearchText}", searchText);
            throw new PurchaseServiceException("Could not search purchases. Please try again.", ex);
        }
    }
    public async Task<Purchase> CreatePurchaseAsync(
        Purchase purchase,
        IReadOnlyCollection<PurchaseItem> items,
        CancellationToken ct = default)
    {
        await ValidatePurchaseAsync(purchase, items, excludePurchaseId: null, ct);
        try
        {
            await CrossContextTransaction.ExecuteAsync(
                procurementDb,
                operationsDb,
                async token =>
                {
                    procurementDb.Purchases.Add(purchase);
                    await procurementDb.SaveChangesAsync(token);
                    foreach (var item in items)
                    {
                        var domainItem = PurchaseItem.Create(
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
                        procurementDb.PurchaseItems.Add(domainItem);
                        await ApplyStockInAsync(purchase, domainItem, token);
                    }
                    await procurementDb.SaveChangesAsync(token);
                    await operationsDb.SaveChangesAsync(token);
                },
                ct);
            await AddAuditAsync(purchase, AuditActions.Create, $"Invoice {purchase.InvoiceNumber} ({items.Count} item(s))", ct);
            return purchase;
        }
        catch (Exception ex) when (ex is not PurchaseValidationException)
        {
            logger.LogError(ex, "Failed to create purchase {InvoiceNumber}", purchase.InvoiceNumber);
            throw new PurchaseServiceException("Could not save this purchase. No stock was updated.", ex);
        }
    }
    public async Task<Purchase> UpdatePurchaseAsync(
        Purchase purchase,
        IReadOnlyCollection<PurchaseItem> items,
        CancellationToken ct = default)
    {
        await ValidatePurchaseAsync(purchase, items, excludePurchaseId: purchase.Id, ct);
        try
        {
            await CrossContextTransaction.ExecuteAsync(
                procurementDb,
                operationsDb,
                async token =>
                {
                    var existing = await procurementDb.Purchases
                        .FirstOrDefaultAsync(p => p.Id == purchase.Id, token)
                        ?? throw new PurchaseValidationException("Purchase was not found.");
                    var existingItems = await procurementDb.PurchaseItems
                        .Where(i => i.PurchaseId == purchase.Id)
                        .ToListAsync(token);
                    foreach (var oldItem in existingItems)
                    {
                        await ReverseStockAsync(existing, oldItem, "Reversed before purchase update", token);
                    }
                    procurementDb.PurchaseItems.RemoveRange(existingItems);
                    foreach (var item in items)
                    {
                        var domainItem = PurchaseItem.Create(
                            purchaseId: existing.Id,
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
                        procurementDb.PurchaseItems.Add(domainItem);
                        await ApplyStockInAsync(existing, domainItem, token);
                    }
                    await procurementDb.SaveChangesAsync(token);
                    await operationsDb.SaveChangesAsync(token);
                },
                ct);
            await AddAuditAsync(purchase, AuditActions.Update, $"Updated invoice {purchase.InvoiceNumber} ({items.Count} item(s))", ct);
            return purchase;
        }
        catch (Exception ex) when (ex is not PurchaseValidationException)
        {
            logger.LogError(ex, "Failed to update purchase {PurchaseId}", purchase.Id);
            throw new PurchaseServiceException("Could not update this purchase. Please try again.", ex);
        }
    }
    public Task CancelPurchaseAsync(Guid id, string? reason = null, CancellationToken ct = default)
        => ChangePurchaseStatusAsync(id, PurchaseStatus.Cancelled, AuditActions.Cancel, reason ?? "Cancelled", ct);
    public Task DeletePurchaseAsync(Guid id, CancellationToken ct = default)
        => ChangePurchaseStatusAsync(id, PurchaseStatus.Deleted, AuditActions.Delete, "Deleted from Purchase GRN", ct);
    public async Task<string> GeneratePurchaseNumberAsync(CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var prefix = $"PUR-{today:yyyyMMdd}-";
        var count = await procurementDb.Purchases
            .AsNoTracking()
            .CountAsync(p => p.PurchaseNumber.StartsWith(prefix), ct);
        string purchaseNumber;
        do
        {
            count++;
            purchaseNumber = $"{prefix}{count:D4}";
        }
        while (await procurementDb.Purchases.AsNoTracking().AnyAsync(p => p.PurchaseNumber == purchaseNumber, ct));
        return purchaseNumber;
    }
    private IQueryable<PurchaseListItem> BuildListQuery()
    {
        return from purchase in procurementDb.Purchases.AsNoTracking()
               join supplier in procurementDb.Suppliers.AsNoTracking()
                   on purchase.SupplierId equals supplier.Id
               where purchase.Status != PurchaseStatus.Deleted
               select new PurchaseListItem
               {
                   Id = purchase.Id,
                   PurchaseNumber = purchase.PurchaseNumber,
                   SupplierName = supplier.SupplierName,
                   InvoiceNumber = purchase.InvoiceNumber,
                   InvoiceDate = purchase.InvoiceDate,
                   PurchaseDate = purchase.PurchaseDate,
                   GrandTotal = purchase.GrandTotal,
                   Status = purchase.Status,
                   PurchaseDateText = purchase.PurchaseDate.ToString("dd-MMM-yyyy"),
                   InvoiceDateText = purchase.InvoiceDate.ToString("dd-MMM-yyyy")
               };
    }
    private async Task ChangePurchaseStatusAsync(
        Guid id,
        string targetStatus,
        string auditAction,
        string reason,
        CancellationToken ct)
    {
        Purchase? purchase = null;
        try
        {
            await CrossContextTransaction.ExecuteAsync(
                procurementDb,
                operationsDb,
                async token =>
                {
                    purchase = await procurementDb.Purchases
                        .FirstOrDefaultAsync(p => p.Id == id, token)
                        ?? throw new PurchaseValidationException("Purchase was not found.");
                    if (purchase.Status != PurchaseStatus.Completed)
                    {
                        throw new PurchaseValidationException($"Purchase is already {purchase.Status}.");
                    }
                    var items = await procurementDb.PurchaseItems
                        .Where(i => i.PurchaseId == id)
                        .ToListAsync(token);
                    foreach (var item in items)
                    {
                        await ReverseStockAsync(purchase, item, reason, token);
                    }
                    purchase.SetStatus(targetStatus);
                    await procurementDb.SaveChangesAsync(token);
                    await operationsDb.SaveChangesAsync(token);
                },
                ct);
            if (purchase is not null)
            {
                await AddAuditAsync(purchase, auditAction, $"{targetStatus}: {reason}", ct);
            }
        }
        catch (Exception ex) when (ex is not PurchaseValidationException)
        {
            logger.LogError(ex, "Failed to change purchase {PurchaseId} status to {Status}", id, targetStatus);
            throw new PurchaseServiceException($"Could not mark purchase as {targetStatus}. Please try again.", ex);
        }
    }
    private async Task ApplyStockInAsync(Purchase purchase, PurchaseItem item, CancellationToken ct)
    {
        var unitsPerStrip = await GetUnitsPerStripAsync(item.MedicineId, ct);
        var receivedQty = RetailPricingCalculator.ToBaseUnits(
            item.Quantity + item.FreeQuantity,
            unitsPerStrip,
            isLoose: false);
        var batch = await operationsDb.Batches.FirstOrDefaultAsync(b =>
            b.MedicineId == item.MedicineId && b.BatchNumber == item.BatchNumber, ct);
        if (batch is null)
        {
            batch = Batch.Create(
                medicineId: item.MedicineId,
                batchNumber: item.BatchNumber,
                expiryDate: item.ExpiryDate,
                purchaseRate: item.PurchaseRate,
                mrp: item.Mrp,
                sellingPrice: item.SellingPrice,
                gstPercentage: item.GstPercentage,
                initialQuantity: receivedQty,
                manufactureDate: item.ManufactureDate,
                purchaseId: purchase.Id,
                ptr: item.Ptr,
                pts: item.Pts);
            operationsDb.Batches.Add(batch);
            await operationsDb.SaveChangesAsync(ct);
        }
        else
        {
            batch.ReceiveStock(receivedQty);
            batch.UpdatePrices(item.PurchaseRate, item.Mrp, item.SellingPrice, item.GstPercentage, item.Ptr, item.Pts);
        }
        operationsDb.StockTransactions.Add(StockTransaction.Record(
            medicineId: item.MedicineId,
            batchId: batch.Id,
            transactionType: StockTransactionType.PurchaseIn,
            quantityChange: receivedQty,
            balanceAfter: batch.QuantityAvailable,
            referenceType: nameof(Purchase),
            referenceId: purchase.Id,
            referenceNumber: purchase.PurchaseNumber,
            remarks: $"GRN invoice {purchase.InvoiceNumber}"));
    }
    private async Task ReverseStockAsync(Purchase purchase, PurchaseItem item, string remarks, CancellationToken ct)
    {
        var unitsPerStrip = await GetUnitsPerStripAsync(item.MedicineId, ct);
        var qty = RetailPricingCalculator.ToBaseUnits(
            item.Quantity + item.FreeQuantity,
            unitsPerStrip,
            isLoose: false);
        var batch = await operationsDb.Batches.FirstOrDefaultAsync(b =>
            b.MedicineId == item.MedicineId && b.BatchNumber == item.BatchNumber, ct);
        if (batch is null)
        {
            return;
        }
        batch.ReverseReceipt(qty);
        operationsDb.StockTransactions.Add(StockTransaction.Record(
            medicineId: item.MedicineId,
            batchId: batch.Id,
            transactionType: StockTransactionType.ReturnOut,
            quantityChange: -qty,
            balanceAfter: batch.QuantityAvailable,
            referenceType: nameof(Purchase),
            referenceId: purchase.Id,
            referenceNumber: purchase.PurchaseNumber,
            remarks: remarks));
    }
    private async Task<int> GetUnitsPerStripAsync(Guid medicineId, CancellationToken ct)
    {
        var packSizeId = await catalogDb.Medicines
            .AsNoTracking()
            .Where(m => m.Id == medicineId)
            .Select(m => m.PackSizeId)
            .FirstOrDefaultAsync(ct);
        if (packSizeId is null)
        {
            return 1;
        }
        var packQty = await catalogDb.PackSizes
            .AsNoTracking()
            .Where(p => p.Id == packSizeId.Value)
            .Select(p => p.Quantity)
            .FirstOrDefaultAsync(ct);
        return packQty >= 1m && decimal.Truncate(packQty) == packQty ? (int)packQty : 1;
    }
    private async Task ValidatePurchaseAsync(
        Purchase purchase,
        IReadOnlyCollection<PurchaseItem> items,
        Guid? excludePurchaseId,
        CancellationToken ct)
    {
        if (items.Count == 0)
        {
            throw new PurchaseValidationException("At least one purchase line item is required.");
        }
        var supplierExists = await procurementDb.Suppliers
            .AsNoTracking()
            .AnyAsync(s => s.Id == purchase.SupplierId && !s.IsDeleted && s.IsActive, ct);
        if (!supplierExists)
        {
            throw new PurchaseValidationException("Selected supplier was not found or is inactive.");
        }
        var duplicateInvoice = await procurementDb.Purchases
            .AsNoTracking()
            .AnyAsync(p =>
                p.SupplierId == purchase.SupplierId &&
                p.InvoiceNumber == purchase.InvoiceNumber &&
                p.Status != PurchaseStatus.Deleted &&
                (!excludePurchaseId.HasValue || p.Id != excludePurchaseId.Value), ct);
        if (duplicateInvoice)
        {
            throw new PurchaseValidationException("A purchase with this Invoice Number already exists for the selected supplier.");
        }
        foreach (var item in items)
        {
            var medicineExists = await catalogDb.Medicines
                .AsNoTracking()
                .AnyAsync(m => m.Id == item.MedicineId && m.IsActive, ct);
            if (!medicineExists)
            {
                throw new PurchaseValidationException($"Medicine {item.MedicineId} was not found or is inactive.");
            }
        }
    }
    private async Task AddAuditAsync(Purchase purchase, string action, string details, CancellationToken ct)
    {
        coreDb.AuditLogs.Add(AuditLog.Create(
            module: ModuleName,
            entityName: nameof(Purchase),
            entityId: purchase.Id.ToString(),
            action: action,
            details: $"{purchase.PurchaseNumber} - {details}"));
        await coreDb.SaveChangesAsync(ct);
    }
}
public class PurchaseListItem
{
    public Guid Id { get; set; }
    public string PurchaseNumber { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateOnly InvoiceDate { get; set; }
    public DateOnly PurchaseDate { get; set; }
    public decimal GrandTotal { get; set; }
    public string Status { get; set; } = string.Empty;
    public string PurchaseDateText { get; set; } = string.Empty;
    public string InvoiceDateText { get; set; } = string.Empty;
}
public record PurchaseDetails(Purchase Purchase, List<PurchaseItem> Items);
public class PurchaseValidationException : Exception
{
    public PurchaseValidationException(string message) : base(message) { }
}
public class PurchaseServiceException : Exception
{
    public PurchaseServiceException(string message, Exception innerException) : base(message, innerException) { }
}



