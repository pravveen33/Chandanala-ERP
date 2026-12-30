using Chandanala.ERP.Domain.Common.Base;
namespace Chandanala.ERP.Domain.Operations.Entities;

public enum BatchStatus
{
    Active = 0,
    Quarantined = 1,
    Recalled = 2,
    Blocked = 3
}

public sealed class Batch : AuditableEntity
{
    private Batch() { }
    public Guid MedicineId { get; private set; }
    public Guid? PurchaseId { get; private set; }
    public Guid? LocationId { get; private set; }
    public string BatchNumber { get; private set; } = string.Empty;
    public DateOnly? ManufactureDate { get; private set; }
    public DateOnly ExpiryDate { get; private set; }
    public decimal PurchaseRate { get; private set; }
    public decimal Mrp { get; private set; }
    public decimal? Ptr { get; private set; }
    public decimal? Pts { get; private set; }
    public decimal SellingPrice { get; private set; }
    public decimal GstPercentage { get; private set; }
    public int QuantityReceived { get; private set; }
    public int QuantityAvailable { get; private set; }
    public int ReservedQuantity { get; private set; }
    public BatchStatus Status { get; private set; } = BatchStatus.Active;
    public string? StatusReason { get; private set; }
    public bool IsActive { get; private set; } = true;
    public int EligibleQuantity => Status == BatchStatus.Active && IsActive
        ? Math.Max(0, QuantityAvailable - ReservedQuantity)
        : 0;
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
        Guid? purchaseId = null,
        Guid? locationId = null,
        decimal? ptr = null,
        decimal? pts = null)
    {
        if (string.IsNullOrWhiteSpace(batchNumber))
            throw new ArgumentException("Batch number is required.");
        if (initialQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(initialQuantity));
        if (locationId == Guid.Empty)
            throw new ArgumentException("LocationId cannot be Guid.Empty.", nameof(locationId));
        return new Batch
        {
            MedicineId = medicineId,
            PurchaseId = purchaseId,
            LocationId = locationId,
            BatchNumber = batchNumber.Trim(),
            ManufactureDate = manufactureDate,
            ExpiryDate = expiryDate,
            PurchaseRate = purchaseRate,
            Mrp = mrp,
            Ptr = ptr,
            Pts = pts,
            SellingPrice = sellingPrice,
            GstPercentage = gstPercentage,
            QuantityReceived = initialQuantity,
            QuantityAvailable = initialQuantity,
            IsActive = true
        };
    }
    public void AssignLocation(Guid? locationId)
    {
        if (locationId == Guid.Empty)
            throw new ArgumentException("LocationId cannot be Guid.Empty.", nameof(locationId));
        LocationId = locationId;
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
        if (ReservedQuantity > QuantityAvailable)
            ReservedQuantity = QuantityAvailable;
    }
    public void AdjustStock(int newQuantity)
    {
        if (newQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(newQuantity));
        QuantityAvailable = newQuantity;
        if (ReservedQuantity > QuantityAvailable)
            ReservedQuantity = QuantityAvailable;
    }
    public void SetStatus(BatchStatus status, string? reason = null)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status), $"Unsupported batch status '{status}'.");
        Status = status;
        StatusReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }
    public void Reserve(int quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Reservation quantity must be greater than zero.");
        if (Status != BatchStatus.Active || !IsActive)
            throw new InvalidOperationException($"Cannot reserve stock from batch '{BatchNumber}' in status '{Status}'.");
        if (ReservedQuantity + quantity > QuantityAvailable)
            throw new InvalidOperationException($"Cannot reserve {quantity} from batch '{BatchNumber}'. Eligible: {EligibleQuantity}.");
        ReservedQuantity += quantity;
    }
    public void ReleaseReservation(int quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Release quantity must be greater than zero.");
        if (quantity > ReservedQuantity)
            throw new InvalidOperationException($"Cannot release {quantity} from batch '{BatchNumber}'. Reserved: {ReservedQuantity}.");
        ReservedQuantity -= quantity;
    }
    public void UpdatePrices(decimal purchaseRate, decimal mrp, decimal sellingPrice, decimal gstPercentage, decimal? ptr = null, decimal? pts = null)
    {
        PurchaseRate = purchaseRate;
        Mrp = mrp;
        Ptr = ptr;
        Pts = pts;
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

