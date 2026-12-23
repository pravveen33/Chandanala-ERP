using Chandanala.ERP.Domain.Common.Base;
namespace Chandanala.ERP.Domain.Operations.Entities;

public sealed class Batch : AuditableEntity
{
    private Batch() { }
    public Guid MedicineId { get; private set; }
    public Guid? PurchaseId { get; private set; }
    public string BatchNumber { get; private set; } = string.Empty;
    public DateOnly? ManufactureDate { get; private set; }
    public DateOnly ExpiryDate { get; private set; }
    public decimal PurchaseRate { get; private set; }
    public decimal Mrp { get; private set; }
    public decimal SellingPrice { get; private set; }
    public decimal GstPercentage { get; private set; }
    public int QuantityReceived { get; private set; }
    public int QuantityAvailable { get; private set; }
    public bool IsActive { get; private set; } = true;
    // Mapped to PostgreSQL system column xmin in EF configuration
    public uint RowVersion { get; private set; }
    public static Batch Create(
        Guid medicineId,
        string batchNumber,
        DateOnly expiryDate,
        decimal purchaseRate,
        decimal mrp,
        decimal sellingPrice,
        decimal gstPercentage,
        int initialQuantity,
        DateOnly? manufactureDate = null,
        Guid? purchaseId = null)
    {
        if (string.IsNullOrWhiteSpace(batchNumber))
            throw new ArgumentException("Batch number is required.");
        if (initialQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(initialQuantity));
        return new Batch
        {
            MedicineId = medicineId,
            PurchaseId = purchaseId,
            BatchNumber = batchNumber.Trim(),
            ManufactureDate = manufactureDate,
            ExpiryDate = expiryDate,
            PurchaseRate = purchaseRate,
            Mrp = mrp,
            SellingPrice = sellingPrice,
            GstPercentage = gstPercentage,
            QuantityReceived = initialQuantity,
            QuantityAvailable = initialQuantity,
            IsActive = true
        };
    }
    public void ReceiveStock(int quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));
        QuantityReceived += quantity;
        QuantityAvailable += quantity;
    }
    public void DeductStock(int quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));
        if (QuantityAvailable < quantity)
            throw new InvalidOperationException($"Insufficient stock in batch '{BatchNumber}'. Available: {QuantityAvailable}, Requested: {quantity}.");
        QuantityAvailable -= quantity;
    }
    public void AdjustStock(int newQuantity)
    {
        if (newQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(newQuantity));
        QuantityAvailable = newQuantity;
    }
    public void UpdatePrices(decimal purchaseRate, decimal mrp, decimal sellingPrice, decimal gstPercentage)
    {
        PurchaseRate = purchaseRate;
        Mrp = mrp;
        SellingPrice = sellingPrice;
        GstPercentage = gstPercentage;
    }
    public void ReverseReceipt(int quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));
        if (QuantityAvailable < quantity)
            throw new InvalidOperationException($"Cannot reverse batch '{BatchNumber}' because some stock has already been sold or adjusted.");
        QuantityReceived -= quantity;
        QuantityAvailable -= quantity;
    }
}

