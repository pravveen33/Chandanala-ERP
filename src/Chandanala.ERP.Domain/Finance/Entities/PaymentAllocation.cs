using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class PaymentAllocation : BaseEntity
{
    private PaymentAllocation()
    {
    }

    public Guid PaymentVoucherId { get; private set; }

    public PaymentAllocationTargetType TargetType { get; private set; }

    public Guid TargetId { get; private set; }

    public string? TargetReferenceNumber { get; private set; }

    public decimal AllocatedAmount { get; private set; }

    public static PaymentAllocation Create(
        Guid paymentVoucherId,
        PaymentAllocationTargetType targetType,
        Guid targetId,
        decimal allocatedAmount,
        string? targetReferenceNumber = null)
    {
        if (paymentVoucherId == Guid.Empty)
            throw new ArgumentException("PaymentVoucherId is required.", nameof(paymentVoucherId));

        if (targetId == Guid.Empty)
            throw new ArgumentException("TargetId is required.", nameof(targetId));

        if (allocatedAmount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(allocatedAmount), "AllocatedAmount must be greater than zero.");

        return new PaymentAllocation
        {
            PaymentVoucherId = paymentVoucherId,
            TargetType = targetType,
            TargetId = targetId,
            TargetReferenceNumber = string.IsNullOrWhiteSpace(targetReferenceNumber)
                ? null
                : targetReferenceNumber.Trim(),
            AllocatedAmount = allocatedAmount
        };
    }
}
