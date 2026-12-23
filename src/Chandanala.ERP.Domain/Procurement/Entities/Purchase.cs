using Chandanala.ERP.Domain.Common.Base;
namespace Chandanala.ERP.Domain.Procurement.Entities;

public static class PurchaseStatus
{
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
    public const string Deleted = "Deleted";
}
public sealed class Purchase : AuditableEntity
{
    private readonly List<PurchaseItem> _items = new();
    private Purchase() { }
    public string PurchaseNumber { get; private set; } = string.Empty;
    public Guid SupplierId { get; private set; }
    public string InvoiceNumber { get; private set; } = string.Empty;
    public DateOnly InvoiceDate { get; private set; }
    public DateOnly PurchaseDate { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal GstAmount { get; private set; }
    public decimal OtherCharges { get; private set; }
    public decimal RoundOff { get; private set; }
    public decimal GrandTotal { get; private set; }
    public string Status { get; private set; } = PurchaseStatus.Completed;
    public string Remarks { get; private set; } = string.Empty;
    public Supplier? Supplier { get; private set; }
    public IReadOnlyCollection<PurchaseItem> Items => _items.AsReadOnly();
    public static Purchase Create(
        string purchaseNumber,
        Guid supplierId,
        string invoiceNumber,
        DateOnly invoiceDate,
        DateOnly purchaseDate,
        decimal subtotal,
        decimal discountAmount,
        decimal gstAmount,
        decimal otherCharges,
        decimal roundOff,
        decimal grandTotal,
        string remarks = "")
    {
        if (string.IsNullOrWhiteSpace(purchaseNumber))
            throw new ArgumentException("Purchase number is required.");
        if (string.IsNullOrWhiteSpace(invoiceNumber))
            throw new ArgumentException("Invoice number is required.");
        return new Purchase
        {
            PurchaseNumber = purchaseNumber.Trim(),
            SupplierId = supplierId,
            InvoiceNumber = invoiceNumber.Trim(),
            InvoiceDate = invoiceDate,
            PurchaseDate = purchaseDate,
            Subtotal = subtotal,
            DiscountAmount = discountAmount,
            GstAmount = gstAmount,
            OtherCharges = otherCharges,
            RoundOff = roundOff,
            GrandTotal = grandTotal,
            Status = PurchaseStatus.Completed,
            Remarks = remarks.Trim()
        };
    }
    public void AddItem(PurchaseItem item) => _items.Add(item);
    public void SetStatus(string status)
    {
        if (status is not (PurchaseStatus.Completed or PurchaseStatus.Cancelled or PurchaseStatus.Deleted))
            throw new ArgumentException($"Unsupported purchase status '{status}'.");
        Status = status;
    }
}
