using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class PaymentVoucher : AuditableEntity
{
    private readonly List<PaymentAllocation> _allocations = new();

    private PaymentVoucher()
    {
    }

    public string VoucherNumber { get; private set; } = string.Empty;

    public Guid SupplierId { get; private set; }

    public DateOnly PaymentDate { get; private set; }

    public SettlementPaymentMode PaymentMode { get; private set; }

    public string? ReferenceNumber { get; private set; }

    public decimal TotalAmount { get; private set; }

    public decimal AllocatedAmount { get; private set; }

    public decimal UnallocatedAmount => TotalAmount - AllocatedAmount;

    public SettlementVoucherStatus Status { get; private set; } = SettlementVoucherStatus.Draft;

    public string? Remarks { get; private set; }

    public string? ApprovedBy { get; private set; }

    public DateTimeOffset? ApprovedAtUtc { get; private set; }

    public string? SettledBy { get; private set; }

    public DateTimeOffset? SettledAtUtc { get; private set; }

    public Guid? LinkedJournalEntryId { get; private set; }

    public IReadOnlyCollection<PaymentAllocation> Allocations => _allocations.AsReadOnly();

    public static PaymentVoucher Create(
        string voucherNumber,
        Guid supplierId,
        DateOnly paymentDate,
        SettlementPaymentMode paymentMode,
        decimal totalAmount,
        string? referenceNumber = null,
        string? remarks = null)
    {
        if (string.IsNullOrWhiteSpace(voucherNumber))
            throw new ArgumentException("VoucherNumber is required.", nameof(voucherNumber));

        if (supplierId == Guid.Empty)
            throw new ArgumentException("SupplierId is required.", nameof(supplierId));

        if (totalAmount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(totalAmount), "TotalAmount must be greater than zero.");

        return new PaymentVoucher
        {
            VoucherNumber = voucherNumber.Trim(),
            SupplierId = supplierId,
            PaymentDate = paymentDate,
            PaymentMode = paymentMode,
            ReferenceNumber = string.IsNullOrWhiteSpace(referenceNumber) ? null : referenceNumber.Trim(),
            TotalAmount = totalAmount,
            AllocatedAmount = 0m,
            Status = SettlementVoucherStatus.Draft,
            Remarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim()
        };
    }

    public PaymentAllocation AddAllocation(
        PaymentAllocationTargetType targetType,
        Guid targetId,
        decimal allocatedAmount,
        string? targetReferenceNumber = null)
    {
        EnsureEditable();

        if (allocatedAmount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(allocatedAmount), "AllocatedAmount must be greater than zero.");

        if (AllocatedAmount + allocatedAmount > TotalAmount)
            throw new InvalidOperationException("Total allocated amount cannot exceed PaymentVoucher TotalAmount.");

        var allocation = PaymentAllocation.Create(
            Id,
            targetType,
            targetId,
            allocatedAmount,
            targetReferenceNumber);

        _allocations.Add(allocation);
        AllocatedAmount += allocatedAmount;
        return allocation;
    }

    public void SubmitForApproval()
    {
        if (Status != SettlementVoucherStatus.Draft)
            throw new InvalidOperationException("Only Draft payment vouchers can be submitted for approval.");

        Status = SettlementVoucherStatus.PendingApproval;
    }

    public void Approve(string approvedBy, DateTimeOffset utcNow)
    {
        if (Status is not (SettlementVoucherStatus.Draft or SettlementVoucherStatus.PendingApproval))
            throw new InvalidOperationException("Only Draft or PendingApproval payment vouchers can be approved.");

        if (string.IsNullOrWhiteSpace(approvedBy))
            throw new ArgumentException("ApprovedBy is required.", nameof(approvedBy));

        Status = SettlementVoucherStatus.Approved;
        ApprovedBy = approvedBy.Trim();
        ApprovedAtUtc = utcNow;
    }

    public void MarkSettled(string settledBy, Guid journalEntryId, DateTimeOffset utcNow)
    {
        if (Status != SettlementVoucherStatus.Approved)
            throw new InvalidOperationException("Payment voucher must be Approved before settlement.");

        if (string.IsNullOrWhiteSpace(settledBy))
            throw new ArgumentException("SettledBy is required.", nameof(settledBy));

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Linked JournalEntryId is required for settlement.", nameof(journalEntryId));

        Status = SettlementVoucherStatus.Settled;
        SettledBy = settledBy.Trim();
        SettledAtUtc = utcNow;
        LinkedJournalEntryId = journalEntryId;
    }

    public void Cancel(string? reason = null)
    {
        if (Status == SettlementVoucherStatus.Settled)
            throw new InvalidOperationException("Settled payment vouchers cannot be cancelled.");

        if (Status == SettlementVoucherStatus.Cancelled)
            throw new InvalidOperationException("Payment voucher is already cancelled.");

        Status = SettlementVoucherStatus.Cancelled;
        if (!string.IsNullOrWhiteSpace(reason))
            Remarks = string.IsNullOrWhiteSpace(Remarks) ? reason.Trim() : $"{Remarks} | Cancelled: {reason.Trim()}";
    }

    private void EnsureEditable()
    {
        if (Status is SettlementVoucherStatus.Approved or SettlementVoucherStatus.Settled or SettlementVoucherStatus.Cancelled)
            throw new InvalidOperationException($"Payment voucher cannot be modified when status is {Status}.");
    }
}
