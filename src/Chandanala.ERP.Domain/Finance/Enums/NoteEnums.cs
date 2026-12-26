namespace Chandanala.ERP.Domain.Finance.Enums;

public enum NoteWorkflowStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    PendingSettlement = 3,
    PendingCollection = 4,
    PartiallySettled = 5,
    PartiallyCollected = 6,
    Completed = 7,
    Cancelled = 8
}

public enum CreditNoteType
{
    SalesReturn = 1,
    PurchaseReturn = 2,
    SupplierClaim = 3,
    CustomerAdjustment = 4,
    SupplierAdjustment = 5
}

public enum NoteDocumentCategory
{
    InternalCommercial = 1,
    GstStatutory = 2
}
