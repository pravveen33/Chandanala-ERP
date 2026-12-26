namespace Chandanala.ERP.Application.Finance.Settlements;

public interface ISettlementPostingService
{
    Task<SettleVoucherResult> SettlePaymentVoucherAsync(
        SettlePaymentVoucherRequest request,
        CancellationToken ct = default);

    Task<SettleVoucherResult> SettleReceiptVoucherAsync(
        SettleReceiptVoucherRequest request,
        CancellationToken ct = default);
}
