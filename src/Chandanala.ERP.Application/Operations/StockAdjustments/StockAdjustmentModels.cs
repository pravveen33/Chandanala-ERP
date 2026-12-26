using Chandanala.ERP.Domain.Operations.Entities;

namespace Chandanala.ERP.Application.Operations.StockAdjustments;

public sealed record ExecuteStockAdjustmentRequest(
    Guid StockAdjustmentId,
    string ExecutedBy,
    string? Remarks = null);

public sealed record ExecuteStockAdjustmentResult(
    Guid StockAdjustmentId,
    string AdjustmentNumber,
    Guid BatchId,
    Guid StockTransactionId,
    StockAdjustmentDirection Direction,
    int QuantityUnits,
    int BalanceAfter);
