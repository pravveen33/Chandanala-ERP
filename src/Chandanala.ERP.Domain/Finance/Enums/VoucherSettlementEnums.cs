namespace Chandanala.ERP.Domain.Finance.Enums;

public enum VoucherSettlementStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Settled = 3,
    Cancelled = 4
}

public enum PaymentMode
{
    Cash = 1,
    BankTransfer = 2,
    Upi = 3,
    Cheque = 4,
    Other = 5
}

public enum PaymentAllocationTargetType
{
    PurchaseInvoice = 1,
    CreditNote = 2,
    DebitNote = 3,
    Advance = 4
}

public enum ReceiptAllocationTargetType
{
    SalesInvoice = 1,
    CreditNote = 2,
    Advance = 3
}
