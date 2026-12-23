using Chandanala.ERP.Domain.Common.Base;
namespace Chandanala.ERP.Domain.Operations.Entities;

public sealed class SaleItem : AuditableEntity
{
    private SaleItem() { }
    public Guid SaleId { get; private set; }
    public Guid MedicineId { get; private set; }
    public Guid BatchId { get; private set; }
    public string BatchNumber { get; private set; } = string.Empty;
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal Mrp { get; private set; }
    public decimal DiscountPercentage { get; private set; }
    public decimal GstPercentage { get; private set; }
    public decimal LineTotal { get; private set; }
    public Sale? Sale { get; private set; }
    public Batch? Batch { get; private set; }
    public static SaleItem Create(
        Guid saleId,
        Guid medicineId,
        Guid batchId,
        string batchNumber,
        int quantity,
        decimal unitPrice,
        decimal mrp,
        decimal discountPercentage,
        decimal gstPercentage,
        decimal lineTotal)
    {
        if (string.IsNullOrWhiteSpace(batchNumber))
            throw new ArgumentException("Batch number is required.");
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));
        return new SaleItem
        {
            SaleId = saleId,
            MedicineId = medicineId,
            BatchId = batchId,
            BatchNumber = batchNumber.Trim(),
            Quantity = quantity,
            UnitPrice = unitPrice,
            Mrp = mrp,
            DiscountPercentage = discountPercentage,
            GstPercentage = gstPercentage,
            LineTotal = lineTotal
        };
    }
}
