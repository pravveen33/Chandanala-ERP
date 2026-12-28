namespace Chandanala.ERP.Domain.Mdm;

public enum ExternalEntityType
{
    Product = 1,
    Supplier = 2,
    Customer = 3,
    PurchaseHeader = 4,
    PurchaseLine = 5,
    SaleHeader = 6,
    SaleLine = 7,
    StockMovement = 8
}

public enum ExternalReferenceStatus
{
    Verified = 1,
    PendingReview = 2,
    Ambiguous = 3,
    Rejected = 4
}
