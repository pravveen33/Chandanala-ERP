using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Operations.Entities;

public enum StockAdjustmentReason
{
    Expiry = 1,
    Breakage = 2,
    CountDiscrepancy = 3,
    Damage = 4,
    Other = 99
}

public enum StockAdjustmentDirection
{
    In = 1,
    Out = 2
}

public enum StockAdjustmentStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Cancelled = 3
}

public sealed class StockAdjustment : AuditableEntity
{
    private StockAdjustment()
    {
    }

    public string AdjustmentNumber { get; private set; } = string.Empty;

    public Guid BatchId { get; private set; }

    public Guid MedicineId { get; private set; }

    public string BatchNumber { get; private set; } = string.Empty;

    public DateOnly AdjustmentDate { get; private set; }

    public StockAdjustmentReason Reason { get; private set; }

    public StockAdjustmentDirection Direction { get; private set; }

    public decimal Quantity { get; private set; }

    public string? Remarks { get; private set; }

    public StockAdjustmentStatus Status { get; private set; } = StockAdjustmentStatus.Draft;

    public string? ApprovedBy { get; private set; }

    public DateTimeOffset? ApprovedAtUtc { get; private set; }

    public Guid? LinkedStockTransactionId { get; private set; }

    public static StockAdjustment Create(
        string adjustmentNumber,
        Guid batchId,
        Guid medicineId,
        string batchNumber,
        DateOnly adjustmentDate,
        StockAdjustmentReason reason,
        StockAdjustmentDirection direction,
        decimal quantity,
        string? remarks = null)
    {
        if (string.IsNullOrWhiteSpace(adjustmentNumber))
            throw new ArgumentException("AdjustmentNumber is required.", nameof(adjustmentNumber));

        if (batchId == Guid.Empty)
            throw new ArgumentException("BatchId is required.", nameof(batchId));

        if (medicineId == Guid.Empty)
            throw new ArgumentException("MedicineId is required.", nameof(medicineId));

        if (string.IsNullOrWhiteSpace(batchNumber))
            throw new ArgumentException("BatchNumber is required.", nameof(batchNumber));

        if (quantity <= 0m)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than zero.");

        return new StockAdjustment
        {
            AdjustmentNumber = adjustmentNumber.Trim(),
            BatchId = batchId,
            MedicineId = medicineId,
            BatchNumber = batchNumber.Trim(),
            AdjustmentDate = adjustmentDate,
            Reason = reason,
            Direction = direction,
            Quantity = quantity,
            Remarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim(),
            Status = StockAdjustmentStatus.Draft
        };
    }

    public void UpdateDetails(decimal quantity, string? remarks)
    {
        if (Status is StockAdjustmentStatus.Approved or StockAdjustmentStatus.Cancelled)
            throw new InvalidOperationException($"Cannot edit StockAdjustment in {Status} status.");

        if (quantity <= 0m)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than zero.");

        Quantity = quantity;
        Remarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim();
    }

    public void SubmitForApproval()
    {
        if (Status != StockAdjustmentStatus.Draft)
            throw new InvalidOperationException($"Only Draft adjustments can be submitted for approval (current: {Status}).");

        Status = StockAdjustmentStatus.PendingApproval;
    }

    public void Approve(string approvedBy, DateTimeOffset approvedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(approvedBy))
            throw new ArgumentException("Approver identity is required.", nameof(approvedBy));

        if (Status != StockAdjustmentStatus.PendingApproval)
            throw new InvalidOperationException($"Only PendingApproval adjustments can be approved (current: {Status}).");

        Status = StockAdjustmentStatus.Approved;
        ApprovedBy = approvedBy.Trim();
        ApprovedAtUtc = approvedAtUtc;
    }

    public void LinkStockTransaction(Guid stockTransactionId)
    {
        if (stockTransactionId == Guid.Empty)
            throw new ArgumentException("StockTransactionId is required.", nameof(stockTransactionId));

        if (Status != StockAdjustmentStatus.Approved)
            throw new InvalidOperationException("Approval is required before posting stock transaction.");

        LinkedStockTransactionId = stockTransactionId;
    }

    public void Cancel()
    {
        if (Status is StockAdjustmentStatus.Approved or StockAdjustmentStatus.Cancelled)
            throw new InvalidOperationException($"Cannot cancel StockAdjustment in {Status} status.");

        Status = StockAdjustmentStatus.Cancelled;
    }
}
