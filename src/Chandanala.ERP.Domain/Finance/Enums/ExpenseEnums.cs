namespace Chandanala.ERP.Domain.Finance.Enums;

public enum ExpenseStatus
{
    Draft = 1,
    PendingApproval = 2,
    Approved = 3,
    Posted = 4,
    Rejected = 5,
    Reversed = 6
}

public enum GstTreatment
{
    EligibleItc = 1,
    IneligibleItc = 2,
    NoGst = 3,
    Exempt = 4
}

public enum ExpensePaymentMode
{
    Cash = 1,
    Upi = 2,
    BankTransfer = 3,
    Neft = 4,
    Rtgs = 5,
    Imps = 6,
    DebitCard = 7,
    CreditCard = 8,
    Cheque = 9,
    Unpaid = 10,
    Partial = 11
}

public enum RecurrenceFrequency
{
    Monthly = 1,
    Quarterly = 2,
    Yearly = 3,
    Custom = 4
}
