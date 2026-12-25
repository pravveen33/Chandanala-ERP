namespace Chandanala.ERP.Domain.DocIntel.Enums;

public enum DocumentType
{
    PurchaseInvoice = 1,
    RetailInvoice = 2,
    WholesaleInvoice = 3,
    HandwrittenPrescription = 4,
    PrintedPrescription = 5,
    MedicineLabel = 6,
    BatchExpiryLabel = 7,
    ExpenseBill = 8,
    ElectricityBill = 9,
    RentReceipt = 10,
    SalaryReceipt = 11,
    TransportBill = 12,
    GstInvoice = 13,
    PaymentReceipt = 14,
    BankStatement = 15,
    ChitReceipt = 16,
    SagamReceipt = 17,
    CorporationBill = 18,
    Other = 99
}

public enum DocumentStatus
{
    Uploaded = 1,
    Queued = 2,
    Processing = 3,
    Extracted = 4,
    NeedsReview = 5,
    Approved = 6,
    Rejected = 7,
    Failed = 8,
    Archived = 9
}

public enum ProposalStatus
{
    DraftProposal = 1,
    InReview = 2,
    Approved = 3,
    Rejected = 4,
    Executed = 5
}

public enum FieldValidationStatus
{
    Valid = 1,
    Warning = 2,
    Invalid = 3,
    Corrected = 4,
    Missing = 5,
    Unreadable = 6,
    Conflict = 7
}
