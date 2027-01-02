using Chandanala.ERP.Application.Operations.Sales;
using Chandanala.ERP.Domain.Finance.Entities;

namespace Chandanala.ERP.Application.Finance.Services;

public sealed record PostCompletedSaleRequest(
    Guid SaleId,
    string InvoiceNumber,
    DateOnly SaleDate,
    decimal Subtotal,
    decimal GstAmount,
    decimal RoundOff,
    decimal GrandTotal,
    string PaymentMode,
    string PostedBy,
    Guid? CustomerId = null,
    bool IsWholesale = false,
    bool IsInterState = false,
    IReadOnlyList<SalePaymentLegCommand>? Payments = null);

public sealed record SalePostingResult(
    Guid SaleId,
    Guid JournalEntryId,
    string VoucherNumber,
    decimal TotalAmount);

public interface ISalePostingService
{
    Task<SalePostingResult> PostCompletedSaleAsync(
        PostCompletedSaleRequest request,
        CancellationToken ct = default);
}
