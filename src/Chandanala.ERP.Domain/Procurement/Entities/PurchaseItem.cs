using Chandanala.ERP.Domain.Common.Base;
namespace Chandanala.ERP.Domain.Procurement.Entities;

public sealed class PurchaseItem : AuditableEntity
{
    private PurchaseItem() { }
    public Guid PurchaseId { get; private set; }
    public Guid MedicineId { get; private set; }
    public string BatchNumber { get; private set; } = string.Empty;
    public DateOnly? ManufactureDate { get; private set; }
    public DateOnly ExpiryDate { get; private set; }
    public decimal PurchaseRate { get; private set; }
    public decimal Mrp { get; private set; }
    public decimal? Ptr { get; private set; }
    public decimal? Pts { get; private set; }
    public decimal SellingPrice { get; private set; }
    public decimal GstPercentage { get; private set; }
    public int Quantity { get; private set; }
    public int FreeQuantity { get; private set; }
    public decimal DiscountPercentage { get; private set; }
    public decimal LineTotal { get; private set; }
    public Purchase? Purchase { get; private set; }
    public static PurchaseItem Create(
        Guid purchaseId,
        Guid medicineId,
        string batchNumber,
        DateOnly? manufactureDate,
        DateOnly expiryDate,
        decimal purchaseRate,
        decimal mrp,
        decimal sellingPrice,
        decimal gstPercentage,
        int quantity,
        int freeQuantity,
        decimal discountPercentage,
        decimal lineTotal,
        decimal? ptr = null,
        decimal? pts = null)
    {
        if (string.IsNullOrWhiteSpace(batchNumber))
            throw new ArgumentException("Batch number is required.");
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));
        return new PurchaseItem
        {
            PurchaseId = purchaseId,
            MedicineId = medicineId,
            BatchNumber = batchNumber.Trim(),
            ManufactureDate = manufactureDate,
            ExpiryDate = expiryDate,
            PurchaseRate = purchaseRate,
            Mrp = mrp,
            Ptr = ptr,
            Pts = pts,
            SellingPrice = sellingPrice,
            GstPercentage = gstPercentage,
            Quantity = quantity,
            FreeQuantity = freeQuantity,
            DiscountPercentage = discountPercentage,
            LineTotal = lineTotal
        };
    }
}
