namespace Chandanala.ERP.Domain.Finance.Enums;

public enum CommitmentType
{
    Chit = 1,
    Sagam = 2,
    Corporation = 3,
    Electricity = 4,
    Water = 5,
    PropertyTax = 6,
    Other = 7
}

public enum OwnershipScope
{
    Business = 1,
    Personal = 2
}

public enum CommitmentStatus
{
    Active = 1,
    Matured = 2,
    Settled = 3,
    Closed = 4,
    Cancelled = 5
}

public enum InstalmentStatus
{
    Pending = 1,
    PartPaid = 2,
    Paid = 3,
    Overdue = 4
}

public enum CommitmentPaymentMode
{
    Cash = 1,
    Upi = 2,
    BankTransfer = 3,
    Neft = 4,
    Rtgs = 5,
    Imps = 6,
    Cheque = 7
}
