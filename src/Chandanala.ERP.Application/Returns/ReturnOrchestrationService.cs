using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Domain.Procurement.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Returns;

public sealed class ReturnOrchestrationService : IReturnOrchestrationService
{
    private static readonly HashSet<string> DisallowedAutomatedActors = new(StringComparer.OrdinalIgnoreCase)
    {
        "AI", "OCR", "SYSTEM", "AUTO", "BOT", "AI-AGENT", "OCR-PIPELINE"
    };

    private readonly IOperationsDbContext _operationsDb;
    private readonly IProcurementDbContext _procurementDb;
    private readonly IFinanceDbContext _financeDb;

    public ReturnOrchestrationService(
        IOperationsDbContext operationsDb,
        IProcurementDbContext procurementDb,
        IFinanceDbContext financeDb)
    {
        _operationsDb = operationsDb ?? throw new ArgumentNullException(nameof(operationsDb));
        _procurementDb = procurementDb ?? throw new ArgumentNullException(nameof(procurementDb));
        _financeDb = financeDb ?? throw new ArgumentNullException(nameof(financeDb));
    }

    public async Task<ProcessSalesReturnResult> ProcessSalesReturnAsync(
        ProcessSalesReturnRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureHumanApprover(request.ApprovedBy);

        if (string.IsNullOrWhiteSpace(request.ReturnNumber))
            throw new ArgumentException("ReturnNumber is required.", nameof(request));

        if (request.OriginalSaleId == Guid.Empty)
            throw new ArgumentException("OriginalSaleId is required.", nameof(request));

        if (request.CustomerId == Guid.Empty)
            throw new ArgumentException("CustomerId is required.", nameof(request));

        if (request.Items is null || request.Items.Count == 0)
            throw new ArgumentException("At least one return item is required.", nameof(request));

        var returnNumber = request.ReturnNumber.Trim();
        var creditNoteNumber = $"CN-{returnNumber}";

        if (await _operationsDb.SalesReturns.AnyAsync(r => r.ReturnNumber == returnNumber, ct)
            || await _financeDb.CreditNotes.AnyAsync(n => n.CreditNoteNumber == creditNoteNumber, ct))
        {
            throw new InvalidOperationException($"Sales return '{returnNumber}' has already been processed.");
        }

        var sale = await _operationsDb.Sales
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.OriginalSaleId, ct)
            ?? throw new InvalidOperationException($"Original sale '{request.OriginalSaleId}' was not found.");

        var saleItems = await _operationsDb.SaleItems
            .AsNoTracking()
            .Where(i => i.SaleId == request.OriginalSaleId)
            .ToListAsync(ct);

        var priorReturns = await _operationsDb.SalesReturns
            .Include(r => r.Items)
            .Where(r => r.OriginalSaleId == request.OriginalSaleId && r.Status != ReturnWorkflowStatus.Cancelled)
            .ToListAsync(ct);

        var soldByKey = saleItems
            .GroupBy(i => (i.MedicineId, i.BatchId))
            .ToDictionary(g => g.Key, g => g.Sum(x => (decimal)x.Quantity));

        var returnedByKey = priorReturns
            .SelectMany(r => r.Items)
            .GroupBy(i => (i.MedicineId, i.BatchId))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

        var totalAmount = request.Items.Sum(i => i.LineTotal);
        if (totalAmount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(request), "Total return amount must be greater than zero.");

        var salesReturn = SalesReturn.Create(
            returnNumber,
            sale.Id,
            sale.InvoiceNumber,
            request.ReturnDate,
            totalAmount,
            request.Reason,
            request.CustomerId);

        var creditNote = CreditNote.Create(
            creditNoteNumber,
            CreditNoteType.SalesReturn,
            request.DocumentCategory,
            request.ReturnDate,
            totalAmount,
            request.Reason,
            customerId: request.CustomerId,
            referenceInvoiceNumber: sale.InvoiceNumber);

        var stockTxIds = new List<Guid>(request.Items.Count);
        var requestedByKey = new Dictionary<(Guid MedicineId, Guid BatchId), decimal>();

        foreach (var line in request.Items)
        {
            var units = ValidateWholePositiveQuantity(line.Quantity, line.BatchNumber);
            var key = (line.MedicineId, line.BatchId);

            if (!soldByKey.TryGetValue(key, out var soldQty))
                throw new InvalidOperationException($"Medicine '{line.MedicineId}' / batch '{line.BatchNumber}' was not part of sale '{sale.InvoiceNumber}'.");

            var alreadyReturned = returnedByKey.GetValueOrDefault(key, 0m);
            var cumulativeRequested = requestedByKey.GetValueOrDefault(key, 0m) + line.Quantity;
            requestedByKey[key] = cumulativeRequested;

            if (alreadyReturned + cumulativeRequested > soldQty)
            {
                throw new InvalidOperationException(
                    $"Return quantity ({alreadyReturned + cumulativeRequested}) exceeds sold quantity ({soldQty}) for batch '{line.BatchNumber}'.");
            }

            var batch = await _operationsDb.Batches
                .FirstOrDefaultAsync(b => b.Id == line.BatchId, ct)
                ?? throw new InvalidOperationException($"Batch '{line.BatchId}' was not found.");

            batch.ReceiveStock(units);

            var stockTx = StockTransaction.Record(
                medicineId: line.MedicineId,
                batchId: line.BatchId,
                transactionType: StockTransactionType.ReturnIn,
                quantityChange: units,
                balanceAfter: batch.QuantityAvailable,
                referenceType: nameof(SalesReturn),
                referenceId: salesReturn.Id,
                referenceNumber: salesReturn.ReturnNumber,
                remarks: $"Sales return against {sale.InvoiceNumber} (Approved by {request.ApprovedBy.Trim()})");

            _operationsDb.StockTransactions.Add(stockTx);
            stockTxIds.Add(stockTx.Id);

            salesReturn.AddItem(line.MedicineId, line.BatchId, line.BatchNumber, line.Quantity, line.UnitRate, line.GstAmount, line.LineTotal);
            creditNote.AddItem(line.MedicineId, line.BatchId, line.BatchNumber, line.Quantity, line.UnitRate, line.GstAmount, line.LineTotal);
        }

        creditNote.SubmitForApproval();
        creditNote.Approve(request.ApprovedBy, request.ApprovedAtUtc);

        salesReturn.SubmitForApproval();
        salesReturn.Approve(request.ApprovedBy, request.ApprovedAtUtc);
        salesReturn.LinkCreditNote(creditNote.Id);
        salesReturn.Complete();

        _operationsDb.SalesReturns.Add(salesReturn);
        _financeDb.CreditNotes.Add(creditNote);

        await _operationsDb.SaveChangesAsync(ct);
        await _financeDb.SaveChangesAsync(ct);

        return new ProcessSalesReturnResult(
            salesReturn.Id,
            salesReturn.ReturnNumber,
            creditNote.Id,
            creditNote.CreditNoteNumber,
            totalAmount,
            stockTxIds);
    }

    public async Task<ProcessPurchaseReturnResult> ProcessPurchaseReturnAsync(
        ProcessPurchaseReturnRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureHumanApprover(request.ApprovedBy);

        if (string.IsNullOrWhiteSpace(request.ReturnNumber))
            throw new ArgumentException("ReturnNumber is required.", nameof(request));

        if (request.OriginalPurchaseId == Guid.Empty)
            throw new ArgumentException("OriginalPurchaseId is required.", nameof(request));

        if (request.Items is null || request.Items.Count == 0)
            throw new ArgumentException("At least one return item is required.", nameof(request));

        var returnNumber = request.ReturnNumber.Trim();
        var creditNoteNumber = $"CN-{returnNumber}";

        if (await _procurementDb.PurchaseReturns.AnyAsync(r => r.ReturnNumber == returnNumber, ct)
            || await _financeDb.CreditNotes.AnyAsync(n => n.CreditNoteNumber == creditNoteNumber, ct))
        {
            throw new InvalidOperationException($"Purchase return '{returnNumber}' has already been processed.");
        }

        var purchase = await _procurementDb.Purchases
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.OriginalPurchaseId, ct)
            ?? throw new InvalidOperationException($"Original purchase '{request.OriginalPurchaseId}' was not found.");

        var purchaseItems = await _procurementDb.PurchaseItems
            .AsNoTracking()
            .Where(i => i.PurchaseId == request.OriginalPurchaseId)
            .ToListAsync(ct);

        var priorReturns = await _procurementDb.PurchaseReturns
            .Include(r => r.Items)
            .Where(r => r.OriginalPurchaseId == request.OriginalPurchaseId && r.Status != ReturnWorkflowStatus.Cancelled)
            .ToListAsync(ct);

        var purchasedByKey = purchaseItems
            .GroupBy(i => (i.MedicineId, i.BatchNumber.Trim().ToUpperInvariant()))
            .ToDictionary(g => g.Key, g => g.Sum(x => (decimal)(x.Quantity + x.FreeQuantity)));

        var returnedByKey = priorReturns
            .SelectMany(r => r.Items)
            .GroupBy(i => (i.MedicineId, i.BatchNumber.Trim().ToUpperInvariant()))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

        var totalAmount = request.Items.Sum(i => i.LineTotal);
        if (totalAmount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(request), "Total return amount must be greater than zero.");

        var purchaseReturn = PurchaseReturn.Create(
            returnNumber,
            purchase.Id,
            purchase.InvoiceNumber,
            purchase.SupplierId,
            request.ReturnDate,
            totalAmount,
            request.Reason);

        var creditNote = CreditNote.Create(
            creditNoteNumber,
            CreditNoteType.PurchaseReturn,
            request.DocumentCategory,
            request.ReturnDate,
            totalAmount,
            request.Reason,
            supplierId: purchase.SupplierId,
            referenceInvoiceNumber: purchase.InvoiceNumber);

        var stockTxIds = new List<Guid>(request.Items.Count);
        var requestedByKey = new Dictionary<(Guid MedicineId, string BatchNumber), decimal>();

        foreach (var line in request.Items)
        {
            var units = ValidateWholePositiveQuantity(line.Quantity, line.BatchNumber);
            var normalizedBatch = line.BatchNumber.Trim().ToUpperInvariant();
            var key = (line.MedicineId, normalizedBatch);

            if (!purchasedByKey.TryGetValue(key, out var purchasedQty))
                throw new InvalidOperationException($"Medicine '{line.MedicineId}' / batch '{line.BatchNumber}' was not part of purchase '{purchase.InvoiceNumber}'.");

            var alreadyReturned = returnedByKey.GetValueOrDefault(key, 0m);
            var cumulativeRequested = requestedByKey.GetValueOrDefault(key, 0m) + line.Quantity;
            requestedByKey[key] = cumulativeRequested;

            if (alreadyReturned + cumulativeRequested > purchasedQty)
            {
                throw new InvalidOperationException(
                    $"Return quantity ({alreadyReturned + cumulativeRequested}) exceeds purchased quantity ({purchasedQty}) for batch '{line.BatchNumber}'.");
            }

            var batch = await _operationsDb.Batches
                .FirstOrDefaultAsync(b => b.Id == line.BatchId, ct)
                ?? throw new InvalidOperationException($"Batch '{line.BatchId}' was not found.");

            if (batch.QuantityAvailable < units)
            {
                throw new InvalidOperationException(
                    $"Insufficient stock in batch '{batch.BatchNumber}' for purchase return. Available: {batch.QuantityAvailable}, Requested: {units}.");
            }

            batch.DeductStock(units);

            var stockTx = StockTransaction.Record(
                medicineId: line.MedicineId,
                batchId: line.BatchId,
                transactionType: StockTransactionType.ReturnOut,
                quantityChange: -units,
                balanceAfter: batch.QuantityAvailable,
                referenceType: nameof(PurchaseReturn),
                referenceId: purchaseReturn.Id,
                referenceNumber: purchaseReturn.ReturnNumber,
                remarks: $"Purchase return against {purchase.InvoiceNumber} (Approved by {request.ApprovedBy.Trim()})");

            _operationsDb.StockTransactions.Add(stockTx);
            stockTxIds.Add(stockTx.Id);

            purchaseReturn.AddItem(line.MedicineId, line.BatchId, line.BatchNumber, line.Quantity, line.UnitRate, line.GstAmount, line.LineTotal);
            creditNote.AddItem(line.MedicineId, line.BatchId, line.BatchNumber, line.Quantity, line.UnitRate, line.GstAmount, line.LineTotal);
        }

        creditNote.SubmitForApproval();
        creditNote.Approve(request.ApprovedBy, request.ApprovedAtUtc);

        purchaseReturn.SubmitForApproval();
        purchaseReturn.Approve(request.ApprovedBy, request.ApprovedAtUtc);
        purchaseReturn.LinkCreditNote(creditNote.Id);
        purchaseReturn.Complete();

        _procurementDb.PurchaseReturns.Add(purchaseReturn);
        _financeDb.CreditNotes.Add(creditNote);

        await _operationsDb.SaveChangesAsync(ct);
        await _procurementDb.SaveChangesAsync(ct);
        await _financeDb.SaveChangesAsync(ct);

        return new ProcessPurchaseReturnResult(
            purchaseReturn.Id,
            purchaseReturn.ReturnNumber,
            creditNote.Id,
            creditNote.CreditNoteNumber,
            totalAmount,
            stockTxIds);
    }

    private static void EnsureHumanApprover(string approvedBy)
    {
        if (string.IsNullOrWhiteSpace(approvedBy))
            throw new ArgumentException("Human ApprovedBy identity is required.", nameof(approvedBy));

        var trimmed = approvedBy.Trim();
        if (DisallowedAutomatedActors.Contains(trimmed)
            || trimmed.StartsWith("AI:", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("OCR:", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Automated actor '{trimmed}' cannot approve return execution; explicit human approval is required.");
        }
    }

    private static int ValidateWholePositiveQuantity(decimal quantity, string batchNumber)
    {
        if (quantity <= 0m || quantity > int.MaxValue || decimal.Truncate(quantity) != quantity)
            throw new ArgumentOutOfRangeException(nameof(quantity), $"Return quantity ({quantity}) for batch '{batchNumber}' must be a positive whole unit count.");

        return (int)quantity;
    }
}
