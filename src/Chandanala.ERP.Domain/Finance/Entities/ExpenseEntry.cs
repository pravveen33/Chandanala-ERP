using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class ExpenseEntry : AuditableEntity
{
    private ExpenseEntry()
    {
    }

    public string ExpenseNumber { get; private set; } = string.Empty;

    public DateOnly ExpenseDate { get; private set; }

    public Guid ExpenseAccountId { get; private set; }

    public string? Subcategory { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public string PaidTo { get; private set; } = string.Empty;

    public string? BillNumber { get; private set; }

    public ExpensePaymentMode PaymentMode { get; private set; }

    public decimal AmountPaid { get; private set; }

    public Guid? PaymentAccountId { get; private set; }

    public GstTreatment GstTreatment { get; private set; }

    public string? SupplierGstin { get; private set; }

    public decimal GstRatePercent { get; private set; }

    public decimal TaxableAmount { get; private set; }

    public decimal CgstAmount { get; private set; }

    public decimal SgstAmount { get; private set; }

    public decimal IgstAmount { get; private set; }

    public decimal TotalAmount { get; private set; }

    public string? AttachmentPath { get; private set; }

    public string EnteredBy { get; private set; } = string.Empty;

    public string? ApprovedBy { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    public ExpenseStatus Status { get; private set; } = ExpenseStatus.Draft;

    public Guid? JournalEntryId { get; private set; }

    public Guid? RecurringScheduleId { get; private set; }

    public string? Remarks { get; private set; }

    public static ExpenseEntry Create(
        string expenseNumber,
        DateOnly expenseDate,
        Guid expenseAccountId,
        string description,
        string paidTo,
        ExpensePaymentMode paymentMode,
        decimal amountPaid,
        GstTreatment gstTreatment,
        decimal gstRatePercent,
        decimal taxableAmount,
        decimal cgstAmount,
        decimal sgstAmount,
        decimal igstAmount,
        decimal totalAmount,
        string enteredBy,
        Guid? paymentAccountId = null,
        string? subcategory = null,
        string? billNumber = null,
        string? supplierGstin = null,
        string? attachmentPath = null,
        Guid? recurringScheduleId = null,
        string? remarks = null)
    {
        if (string.IsNullOrWhiteSpace(expenseNumber))
            throw new ArgumentException("ExpenseNumber is required.", nameof(expenseNumber));

        if (expenseAccountId == Guid.Empty)
            throw new ArgumentException("ExpenseAccountId is required.", nameof(expenseAccountId));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description is required.", nameof(description));

        if (string.IsNullOrWhiteSpace(paidTo))
            throw new ArgumentException("PaidTo is required.", nameof(paidTo));

        if (string.IsNullOrWhiteSpace(enteredBy))
            throw new ArgumentException("EnteredBy is required.", nameof(enteredBy));

        if (gstRatePercent < 0m || gstRatePercent > 100m)
            throw new ArgumentOutOfRangeException(nameof(gstRatePercent), "GST rate must be between 0 and 100.");

        if (taxableAmount < 0m || cgstAmount < 0m || sgstAmount < 0m || igstAmount < 0m || amountPaid < 0m)
            throw new ArgumentOutOfRangeException(nameof(taxableAmount), "Monetary amounts cannot be negative.");

        if (totalAmount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(totalAmount), "TotalAmount must be greater than zero.");

        if (totalAmount != taxableAmount + cgstAmount + sgstAmount + igstAmount)
            throw new ArgumentException("TotalAmount must equal TaxableAmount + CgstAmount + SgstAmount + IgstAmount.", nameof(totalAmount));

        if (gstTreatment is GstTreatment.NoGst or GstTreatment.Exempt &&
            (cgstAmount != 0m || sgstAmount != 0m || igstAmount != 0m))
        {
            throw new ArgumentException("GST amounts must be zero when GstTreatment is NoGst or Exempt.", nameof(gstTreatment));
        }

        return new ExpenseEntry
        {
            ExpenseNumber = expenseNumber.Trim(),
            ExpenseDate = expenseDate,
            ExpenseAccountId = expenseAccountId,
            Subcategory = string.IsNullOrWhiteSpace(subcategory) ? null : subcategory.Trim(),
            Description = description.Trim(),
            PaidTo = paidTo.Trim(),
            BillNumber = string.IsNullOrWhiteSpace(billNumber) ? null : billNumber.Trim(),
            PaymentMode = paymentMode,
            AmountPaid = amountPaid,
            PaymentAccountId = paymentAccountId,
            GstTreatment = gstTreatment,
            SupplierGstin = string.IsNullOrWhiteSpace(supplierGstin) ? null : supplierGstin.Trim(),
            GstRatePercent = gstRatePercent,
            TaxableAmount = taxableAmount,
            CgstAmount = cgstAmount,
            SgstAmount = sgstAmount,
            IgstAmount = igstAmount,
            TotalAmount = totalAmount,
            AttachmentPath = string.IsNullOrWhiteSpace(attachmentPath) ? null : attachmentPath.Trim(),
            EnteredBy = enteredBy.Trim(),
            Status = ExpenseStatus.Draft,
            RecurringScheduleId = recurringScheduleId,
            Remarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim()
        };
    }

    public void SubmitForApproval()
    {
        if (Status != ExpenseStatus.Draft)
            throw new InvalidOperationException($"Only Draft expenses can be submitted for approval (current status: {Status}).");

        Status = ExpenseStatus.PendingApproval;
    }

    public void Approve(string approvedBy, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (string.IsNullOrWhiteSpace(approvedBy))
            throw new ArgumentException("ApprovedBy is required.", nameof(approvedBy));

        if (Status != ExpenseStatus.PendingApproval)
            throw new InvalidOperationException($"Only PendingApproval expenses can be approved (current status: {Status}).");

        Status = ExpenseStatus.Approved;
        ApprovedBy = approvedBy.Trim();
        ApprovedAt = timeProvider.GetUtcNow();
    }

    public void MarkPosted(Guid journalEntryId)
    {
        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("JournalEntryId is required.", nameof(journalEntryId));

        if (Status != ExpenseStatus.Approved || JournalEntryId is not null)
            throw new InvalidOperationException($"Only Approved, unposted expenses can be marked Posted (current status: {Status}).");

        JournalEntryId = journalEntryId;
        Status = ExpenseStatus.Posted;
    }

    public void Reject(string remarks)
    {
        if (string.IsNullOrWhiteSpace(remarks))
            throw new ArgumentException("Rejection remarks are required.", nameof(remarks));

        if (Status != ExpenseStatus.PendingApproval)
            throw new InvalidOperationException($"Only PendingApproval expenses can be rejected (current status: {Status}).");

        Remarks = remarks.Trim();
        Status = ExpenseStatus.Rejected;
    }

    public void MarkReversed()
    {
        if (Status != ExpenseStatus.Posted)
            throw new InvalidOperationException($"Only Posted expenses can be marked Reversed (current status: {Status}).");

        Status = ExpenseStatus.Reversed;
    }
}
