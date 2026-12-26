using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class ReceiptAllocation : BaseEntity
{
    private ReceiptAllocation()
    {
    }

    public Guid ReceiptVoucherId { get; private set; }

    public ReceiptAllocationTargetType TargetType { get; private set; }

    public Guid TargetId { get; private set; }

    public string? TargetReferenceNumber { get; private set; }

    public decimal AllocatedAmount { get; private set; }

    public static ReceiptAllocation Create(
        Guid receiptVoucherId,
        ReceiptAllocationTargetType targetType,
        Guid targetId,
        decimal allocatedAmount,
        string? targetReferenceNumber = null)
    {
        if (receiptVoucherId == Guid.Empty)
            throw new ArgumentException("ReceiptVoucherId is required.", nameof(receiptVoucherId));

        if (targetId == Guid.Empty)
            throw new ArgumentException("TargetId is required.", nameof(targetId));

        if (allocatedAmount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(allocatedAmount), "AllocatedAmount must be greater than zero.");

        return new ReceiptAllocation
        {
            ReceiptVoucherId = receiptVoucherId,
            TargetType = targetType,
            TargetId = targetId,
            TargetReferenceNumber = string.IsNullOrWhiteSpace(targetReferenceNumber)
                ? null
                : targetReferenceNumber.Trim(),
            AllocatedAmount = allocatedAmount
        };
    }
}
