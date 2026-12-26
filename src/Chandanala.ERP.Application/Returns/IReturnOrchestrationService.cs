namespace Chandanala.ERP.Application.Returns;

public interface IReturnOrchestrationService
{
    Task<ProcessSalesReturnResult> ProcessSalesReturnAsync(
        ProcessSalesReturnRequest request,
        CancellationToken ct = default);

    Task<ProcessPurchaseReturnResult> ProcessPurchaseReturnAsync(
        ProcessPurchaseReturnRequest request,
        CancellationToken ct = default);
}
