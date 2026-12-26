namespace Chandanala.ERP.Application.Operations.StockAdjustments;

public interface IStockAdjustmentService
{
    Task<ExecuteStockAdjustmentResult> ExecuteAsync(
        ExecuteStockAdjustmentRequest request,
        CancellationToken ct = default);
}
