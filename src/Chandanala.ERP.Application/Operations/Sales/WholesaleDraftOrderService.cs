using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Finance.Services;
using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Operations.Sales;

public sealed class WholesaleDraftOrderService : IWholesaleDraftOrderService
{
    private readonly IOperationsDbContext _operationsDb;
    private readonly ISalePostingService _salePostingService;
    private readonly IWholesaleCreditEvaluator _creditEvaluator;

    public WholesaleDraftOrderService(
        IOperationsDbContext operationsDb,
        ISalePostingService salePostingService,
        IWholesaleCreditEvaluator? creditEvaluator = null)
    {
        _operationsDb = operationsDb ?? throw new ArgumentNullException(nameof(operationsDb));
        _salePostingService = salePostingService ?? throw new ArgumentNullException(nameof(salePostingService));
        _creditEvaluator = creditEvaluator ?? new WholesaleCreditEvaluator();
    }

    public async Task<Guid> SaveDraftAsync(
        SaveDraftOrderRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Lines.Count == 0)
            throw new InvalidOperationException("Cannot save a draft order with no line items.");

        var draft = Sale.Create(
            invoiceNumber: request.DraftNumber,
            saleDate: request.OrderDate,
            subtotal: request.Subtotal,
            discountAmount: request.DiscountAmount,
            gstAmount: request.GstAmount,
            roundOff: request.RoundOff,
            grandTotal: request.GrandTotal,
            paymentMode: request.PaymentMode,
            customerName: request.CustomerName,
            customerPhone: request.CustomerPhone,
            doctorName: request.DoctorName,
            remarks: request.Remarks,
            status: SaleStatus.Draft);

        _operationsDb.Sales.Add(draft);

        foreach (var line in request.Lines)
        {
            _operationsDb.SaleItems.Add(SaleItem.Create(
                saleId: draft.Id,
                medicineId: line.MedicineId,
                batchId: line.BatchId,
                batchNumber: line.BatchNumber,
                quantity: line.Quantity,
                unitPrice: line.UnitPrice,
                mrp: line.Mrp,
                discountPercentage: line.DiscountPercentage,
                gstPercentage: line.GstPercentage,
                lineTotal: line.LineTotal,
                costRateSnapshot: line.CostRateSnapshot,
                soldUnitLabel: line.SoldUnitLabel,
                conversionFactor: line.ConversionFactor));
        }

        await _operationsDb.SaveChangesAsync(ct);
        return draft.Id;
    }

    public async Task<ConvertDraftToSaleResult> ConvertDraftToSaleAsync(
        ConvertDraftToSaleRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.DraftSaleId == Guid.Empty)
            throw new ArgumentException("DraftSaleId is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.InvoiceNumber))
            throw new ArgumentException("InvoiceNumber is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.PostedBy))
            throw new ArgumentException("PostedBy is required.", nameof(request));

        var sale = await _operationsDb.Sales
            .FirstOrDefaultAsync(s => s.Id == request.DraftSaleId, ct)
            ?? throw new InvalidOperationException("Draft order was not found.");

        if (sale.Status != SaleStatus.Draft)
        {
            throw new InvalidOperationException(
                $"Only Draft orders can be converted to an invoice (current status: '{sale.Status}').");
        }

        var creditEvaluation = _creditEvaluator.Evaluate(
            new WholesaleCreditEvaluationInput(
                PaymentMode: sale.PaymentMode,
                OrderTotal: sale.GrandTotal,
                AsOfDate: request.AsOfDate,
                CreditLimit: request.CreditLimit,
                CurrentOutstanding: request.CurrentOutstanding,
                IsCreditHold: request.IsCreditHold,
                CreditDays: request.CreditDays,
                OldestUnpaidInvoiceDueDate: request.OldestUnpaidInvoiceDueDate,
                DrugLicenseNumber: request.DrugLicenseNumber,
                DrugLicenseExpiryDate: request.DrugLicenseExpiryDate,
                RequireDrugLicense: request.RequireDrugLicense));

        if (creditEvaluation.IsBlocked)
        {
            var reasonCodes = string.Join(", ", creditEvaluation.BlockingReasons);
            throw new InvalidOperationException(
                $"Wholesale credit/compliance check blocked ({reasonCodes}). Projected: ₹{creditEvaluation.ProjectedOutstanding:N2}, Limit: {(creditEvaluation.CreditLimit.HasValue ? $"₹{creditEvaluation.CreditLimit.Value:N2}" : "Unset")}.");
        }

        var items = await _operationsDb.SaleItems
            .Where(i => i.SaleId == sale.Id)
            .ToListAsync(ct);

        if (items.Count == 0)
            throw new InvalidOperationException("Cannot convert a draft order with no line items.");

        var batchIds = items.Select(i => i.BatchId).Distinct().ToList();
        var batchesById = await _operationsDb.Batches
            .Where(b => batchIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, ct);

        // Deterministic pre-validation across all lines before any stock mutation
        foreach (var item in items)
        {
            if (!batchesById.TryGetValue(item.BatchId, out var batch))
                throw new InvalidOperationException($"Batch '{item.BatchNumber}' no longer exists.");

            if (!batch.IsActive || batch.Status != BatchStatus.Active)
                throw new InvalidOperationException($"Batch '{batch.BatchNumber}' is not active for sale (status: '{batch.Status}').");

            if (batch.ExpiryDate < request.AsOfDate)
                throw new InvalidOperationException($"Batch '{batch.BatchNumber}' expired on {batch.ExpiryDate:yyyy-MM-dd}.");

            var requiredQty = request.BaseUnitsBySaleItemId is not null &&
                              request.BaseUnitsBySaleItemId.TryGetValue(item.Id, out var overrideQty)
                ? overrideQty
                : item.Quantity;

            if (batch.EligibleQuantity < requiredQty)
            {
                throw new InvalidOperationException(
                    $"Insufficient eligible stock in batch '{batch.BatchNumber}'. Available: {batch.EligibleQuantity}, Required: {requiredQty}.");
            }
        }

        // Deduct stock and record immutable StockTransaction audit entries
        foreach (var item in items)
        {
            var batch = batchesById[item.BatchId];
            var baseQty = request.BaseUnitsBySaleItemId is not null &&
                          request.BaseUnitsBySaleItemId.TryGetValue(item.Id, out var overrideQty)
                ? overrideQty
                : item.Quantity;

            batch.DeductStock(baseQty);
            _operationsDb.StockTransactions.Add(StockTransaction.Record(
                medicineId: item.MedicineId,
                batchId: batch.Id,
                transactionType: StockTransactionType.SaleOut,
                quantityChange: -baseQty,
                balanceAfter: batch.QuantityAvailable,
                referenceType: nameof(Sale),
                referenceId: sale.Id,
                remarks: $"Converted from draft {sale.InvoiceNumber} to {request.InvoiceNumber.Trim()}"));
        }

        sale.PromoteDraftToCompleted(request.InvoiceNumber);
        await _operationsDb.SaveChangesAsync(ct);

        var glResult = await _salePostingService.PostCompletedSaleAsync(
            new PostCompletedSaleRequest(
                SaleId: sale.Id,
                InvoiceNumber: sale.InvoiceNumber,
                SaleDate: sale.SaleDate,
                Subtotal: sale.Subtotal,
                GstAmount: sale.GstAmount,
                RoundOff: sale.RoundOff,
                GrandTotal: sale.GrandTotal,
                PaymentMode: sale.PaymentMode,
                PostedBy: request.PostedBy,
                CustomerId: request.CustomerId,
                IsWholesale: request.IsWholesale,
                IsInterState: request.IsInterState),
            ct);

        return new ConvertDraftToSaleResult(
            SaleId: sale.Id,
            InvoiceNumber: sale.InvoiceNumber,
            JournalEntryId: glResult.JournalEntryId,
            VoucherNumber: glResult.VoucherNumber,
            GrandTotal: sale.GrandTotal);
    }
}
