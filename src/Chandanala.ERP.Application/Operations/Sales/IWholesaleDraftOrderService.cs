namespace Chandanala.ERP.Application.Operations.Sales;

public interface IWholesaleDraftOrderService
{
    Task<Guid> SaveDraftAsync(
        SaveDraftOrderRequest request,
        CancellationToken ct = default);

    Task<ConvertDraftToSaleResult> ConvertDraftToSaleAsync(
        ConvertDraftToSaleRequest request,
        CancellationToken ct = default);
}
