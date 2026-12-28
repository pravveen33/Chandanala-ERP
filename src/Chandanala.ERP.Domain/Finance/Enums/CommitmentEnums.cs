namespace Chandanala.ERP.Domain.Finance.Enums;

public enum CommitmentType
{
    Chit = 1,
    Sagam = 2,
    Corporation = 3,
    Electricity = 4,
    Other = 7,
    Internet = 8,
    Phone = 9,
    Mobile = 10,
    PharmacistFee = 11,
    Stationery = 12,
    CaFee = 13,
    VehicleMaintenance = 14,
    Petrol = 15,
    LabourTax = 16,
    TradeLicenseFee = 17,
    Loan = 18,
    HouseRent = 19,
    StoreRent = 20,
    GodownRent = 21
}

public enum LoanType
{
    BusinessLoan = 1,
    Overdraft = 2,
    PersonalLoan = 3,
    BikeLoan = 4,
    CarLoan = 5,
    HousingLoan = 6,
    GoldLoan = 7,
    EquipmentLoan = 8,
    Other = 9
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
    Cancelled = 5,
    Paused = 6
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
