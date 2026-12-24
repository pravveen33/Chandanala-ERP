namespace Chandanala.ERP.Domain.Finance.Enums;

public enum AccountType
{
    Asset = 1,
    Liability = 2,
    Equity = 3,
    Revenue = 4,
    Expense = 5
}

public enum NormalBalance
{
    Debit = 1,
    Credit = 2
}

public enum JournalEntryStatus
{
    Draft = 1,
    Posted = 2,
    Reversed = 3
}

public enum PartyType
{
    Customer = 1,
    Supplier = 2
}

public enum VoucherType
{
    JV = 1,
    SI = 2,
    PI = 3,
    PAY = 4,
    REC = 5,
    CON = 6,
    DN = 7,
    CN = 8
}
