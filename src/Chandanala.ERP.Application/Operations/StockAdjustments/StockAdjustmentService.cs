using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Operations.StockAdjustments;

public sealed class StockAdjustmentService : IStockAdjustmentService
{
    private readonly IOperationsDbContext _operationsDb;

    public StockAdjustmentService(IOperationsDbContext operationsDb)
    {
        _operationsDb = operationsDb ?? throw new ArgumentNullException(nameof(operationsDb));
    }

    public async Task<ExecuteStockAdjustmentResult> ExecuteAsync(
        ExecuteStockAdjustmentRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.StockAdjustmentId == Guid.Empty)
            throw new ArgumentException("StockAdjustmentId is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.ExecutedBy))
            throw new ArgumentException("ExecutedBy is required.", nameof(request));

        var executedBy = request.ExecutedBy.Trim();

        var adjustment = await _operationsDb.StockAdjustments
            .FirstOrDefaultAsync(a => a.Id == request.StockAdjustmentId, ct)
            ?? throw new InvalidOperationException($"StockAdjustment '{request.StockAdjustmentId}' was not found.");

        if (adjustment.LinkedStockTransactionId is not null)
        {
            throw new InvalidOperationException(
                $"StockAdjustment '{adjustment.AdjustmentNumber}' has already been executed (StockTransactionId: {adjustment.LinkedStockTransactionId}).");
        }

        if (adjustment.Status != StockAdjustmentStatus.Approved)
        {
            throw new InvalidOperationException(
                $"StockAdjustment '{adjustment.AdjustmentNumber}' must be Approved before execution (current status: {adjustment.Status}).");
        }

        if (!string.IsNullOrWhiteSpace(adjustment.ApprovedBy)
            && string.Equals(adjustment.ApprovedBy.Trim(), executedBy, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Separation of duties violation: '{executedBy}' cannot both approve and execute StockAdjustment '{adjustment.AdjustmentNumber}'.");
        }

        if (adjustment.Quantity <= 0m
            || adjustment.Quantity > int.MaxValue
            || decimal.Truncate(adjustment.Quantity) != adjustment.Quantity)
        {
            throw new InvalidOperationException(
                $"StockAdjustment '{adjustment.AdjustmentNumber}' quantity ({adjustment.Quantity}) must be a positive whole unit count.");
        }

        var units = (int)adjustment.Quantity;

        var batch = await _operationsDb.Batches
            .FirstOrDefaultAsync(b => b.Id == adjustment.BatchId, ct)
            ?? throw new InvalidOperationException($"Target batch '{adjustment.BatchId}' was not found.");

        string transactionType;
        int quantityChange;

        if (adjustment.Direction == StockAdjustmentDirection.Out)
        {
            if (batch.QuantityAvailable < units)
            {
                throw new InvalidOperationException(
                    $"Insufficient stock in batch '{batch.BatchNumber}' for outbound adjustment. Available: {batch.QuantityAvailable}, Requested: {units}.");
            }

            batch.DeductStock(units);
            transactionType = StockTransactionType.AdjustmentOut;
            quantityChange = -units;
        }
        else if (adjustment.Direction == StockAdjustmentDirection.In)
        {
            batch.ReceiveStock(units);
            transactionType = StockTransactionType.AdjustmentIn;
            quantityChange = units;
        }
        else
        {
            throw new InvalidOperationException($"Unsupported StockAdjustmentDirection '{adjustment.Direction}'.");
        }

        var reasonNote = string.IsNullOrWhiteSpace(request.Remarks)
            ? adjustment.Remarks
            : request.Remarks.Trim();

        var txRemarks = string.IsNullOrWhiteSpace(reasonNote)
            ? $"Executed by {executedBy} ({adjustment.Reason})"
            : $"Executed by {executedBy} ({adjustment.Reason}): {reasonNote}";

        var stockTransaction = StockTransaction.Record(
            medicineId: adjustment.MedicineId,
            batchId: adjustment.BatchId,
            transactionType: transactionType,
            quantityChange: quantityChange,
            balanceAfter: batch.QuantityAvailable,
            referenceType: nameof(StockAdjustment),
            referenceId: adjustment.Id,
            referenceNumber: adjustment.AdjustmentNumber,
            remarks: txRemarks);

        _operationsDb.StockTransactions.Add(stockTransaction);
        adjustment.LinkStockTransaction(stockTransaction.Id);

        await _operationsDb.SaveChangesAsync(ct);

        return new ExecuteStockAdjustmentResult(
            adjustment.Id,
            adjustment.AdjustmentNumber,
            adjustment.BatchId,
            stockTransaction.Id,
            adjustment.Direction,
            units,
            batch.QuantityAvailable);
    }
}
