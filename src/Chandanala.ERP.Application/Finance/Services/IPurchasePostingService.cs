namespace Chandanala.ERP.Application.Finance.Services;

public sealed record PostCompletedPurchaseRequest(
    Guid PurchaseId,
    string InvoiceNumber,
    DateOnly PurchaseDate,
    Guid SupplierId,
    decimal TaxableAmount,
    decimal GstAmount,
    decimal RoundOff,
    decimal GrandTotal,
    string PostedBy,
    string PaymentMode = "Credit",
    bool IsInterState = false);

public sealed record PurchasePostingResult(
    Guid PurchaseId,
    Guid JournalEntryId,
    string VoucherNumber,
    decimal TotalAmount);

public interface IPurchasePostingService
{
    Task<PurchasePostingResult> PostCompletedPurchaseAsync(
        PostCompletedPurchaseRequest request,
        CancellationToken ct = default);
}
