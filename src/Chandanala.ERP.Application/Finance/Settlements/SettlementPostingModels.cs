using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Application.Finance.Settlements;

public sealed record SettlePaymentVoucherRequest(
    Guid VoucherId,
    string SettledBy,
    DateTimeOffset SettledAtUtc,
    string? CashOrBankAccountCode = null,
    string? Narration = null);

public sealed record SettleReceiptVoucherRequest(
    Guid VoucherId,
    string SettledBy,
    DateTimeOffset SettledAtUtc,
    string? CashOrBankAccountCode = null,
    string? Narration = null);

public sealed record SettleVoucherResult(
    Guid VoucherId,
    string VoucherNumber,
    Guid JournalEntryId,
    decimal TotalAmount,
    VoucherSettlementStatus Status,
    DateTimeOffset SettledAtUtc);
