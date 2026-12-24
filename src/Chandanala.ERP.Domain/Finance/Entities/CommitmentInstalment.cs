using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class CommitmentInstalment : AuditableEntity
{
    private CommitmentInstalment()
    {
    }

    public Guid CommitmentId { get; private set; }

    public string PeriodLabel { get; private set; } = string.Empty;

    public DateOnly DueDate { get; private set; }

    public decimal AmountDue { get; private set; }

    public decimal PaidAmount { get; private set; }

    public InstalmentStatus Status { get; private set; } = InstalmentStatus.Pending;

    public string? Remarks { get; private set; }

    public decimal PendingAmount => AmountDue - PaidAmount;

    public static CommitmentInstalment Create(
        Guid commitmentId,
        string periodLabel,
        DateOnly dueDate,
        decimal amountDue,
        string? remarks = null)
    {
        if (commitmentId == Guid.Empty)
            throw new ArgumentException("CommitmentId is required.", nameof(commitmentId));

        if (string.IsNullOrWhiteSpace(periodLabel))
            throw new ArgumentException("PeriodLabel is required.", nameof(periodLabel));

        if (amountDue <= 0m)
            throw new ArgumentOutOfRangeException(nameof(amountDue), "AmountDue must be greater than zero.");

        return new CommitmentInstalment
        {
            CommitmentId = commitmentId,
            PeriodLabel = periodLabel.Trim(),
            DueDate = dueDate,
            AmountDue = amountDue,
            PaidAmount = 0m,
            Status = InstalmentStatus.Pending,
            Remarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim()
        };
    }

    public void RecordPayment(decimal amount, DateOnly paymentDate, bool hasEvidenceOrApproval)
    {
        if (amount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount must be greater than zero.");

        if (PaidAmount + amount > AmountDue)
            throw new InvalidOperationException("Payment amount exceeds remaining pending amount.");

        var updatedPaid = PaidAmount + amount;
        if (updatedPaid == AmountDue && !hasEvidenceOrApproval)
            throw new InvalidOperationException("Cannot complete instalment payment without evidence or approval.");

        PaidAmount = updatedPaid;
        RefreshStatus(paymentDate);
    }

    public void RefreshStatus(DateOnly asOfDate)
    {
        if (PaidAmount >= AmountDue)
        {
            Status = InstalmentStatus.Paid;
        }
        else if (PaidAmount > 0m)
        {
            Status = InstalmentStatus.PartPaid;
        }
        else if (asOfDate > DueDate)
        {
            Status = InstalmentStatus.Overdue;
        }
        else
        {
            Status = InstalmentStatus.Pending;
        }
    }
}
