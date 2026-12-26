using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Operations.Entities;

public enum ReturnWorkflowStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Completed = 3,
    Cancelled = 4
}

public sealed class SalesReturn : AuditableEntity
{
    private readonly List<SalesReturnItem> _items = new();

    private SalesReturn()
    {
    }

    public string ReturnNumber { get; private set; } = string.Empty;

    public Guid OriginalSaleId { get; private set; }

    public string OriginalInvoiceNumber { get; private set; } = string.Empty;

    public Guid? CustomerId { get; private set; }

    public DateOnly ReturnDate { get; private set; }

    public decimal TotalAmount { get; private set; }

    public ReturnWorkflowStatus Status { get; private set; } = ReturnWorkflowStatus.Draft;

    public string Reason { get; private set; } = string.Empty;

    public string? ApprovedBy { get; private set; }

    public DateTimeOffset? ApprovedAtUtc { get; private set; }

    public Guid? LinkedCreditNoteId { get; private set; }

    public IReadOnlyCollection<SalesReturnItem> Items => _items.AsReadOnly();

    public static SalesReturn Create(
        string returnNumber,
        Guid originalSaleId,
        string originalInvoiceNumber,
        DateOnly returnDate,
        decimal totalAmount,
        string reason,
        Guid? customerId = null)
    {
        if (string.IsNullOrWhiteSpace(returnNumber))
            throw new ArgumentException("ReturnNumber is required.", nameof(returnNumber));

        if (originalSaleId == Guid.Empty)
            throw new ArgumentException("OriginalSaleId is required.", nameof(originalSaleId));

        if (string.IsNullOrWhiteSpace(originalInvoiceNumber))
            throw new ArgumentException("OriginalInvoiceNumber is required.", nameof(originalInvoiceNumber));

        if (totalAmount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(totalAmount), "TotalAmount must be greater than zero.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Reason is required.", nameof(reason));

        return new SalesReturn
        {
            ReturnNumber = returnNumber.Trim(),
            OriginalSaleId = originalSaleId,
            OriginalInvoiceNumber = originalInvoiceNumber.Trim(),
            CustomerId = customerId == Guid.Empty ? null : customerId,
            ReturnDate = returnDate,
            TotalAmount = totalAmount,
            Reason = reason.Trim(),
            Status = ReturnWorkflowStatus.Draft,
            LinkedCreditNoteId = null
        };
    }

    public SalesReturnItem AddItem(
        Guid medicineId,
        Guid batchId,
        string batchNumber,
        decimal quantity,
        decimal unitRate,
        decimal gstAmount,
        decimal lineTotal)
    {
        if (Status != ReturnWorkflowStatus.Draft)
            throw new InvalidOperationException($"Cannot modify items when SalesReturn is in {Status} status.");

        var item = SalesReturnItem.Create(Id, medicineId, batchId, batchNumber, quantity, unitRate, gstAmount, lineTotal);
        _items.Add(item);
        return item;
    }

    public void SubmitForApproval()
    {
        if (Status != ReturnWorkflowStatus.Draft)
            throw new InvalidOperationException($"Only Draft sales returns can be submitted for approval (current: {Status}).");

        Status = ReturnWorkflowStatus.PendingApproval;
    }

    public void Approve(string approvedBy, DateTimeOffset approvedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(approvedBy))
            throw new ArgumentException("Approver identity is required.", nameof(approvedBy));

        if (Status != ReturnWorkflowStatus.PendingApproval)
            throw new InvalidOperationException($"Only PendingApproval sales returns can be approved (current: {Status}).");

        Status = ReturnWorkflowStatus.Approved;
        ApprovedBy = approvedBy.Trim();
        ApprovedAtUtc = approvedAtUtc;
    }

    public void LinkCreditNote(Guid creditNoteId)
    {
        if (creditNoteId == Guid.Empty)
            throw new ArgumentException("CreditNoteId is required.", nameof(creditNoteId));

        if (Status is not (ReturnWorkflowStatus.Approved or ReturnWorkflowStatus.Completed))
            throw new InvalidOperationException("SalesReturn must be Approved before linking a CreditNote.");

        LinkedCreditNoteId = creditNoteId;
    }

    public void Complete()
    {
        if (Status != ReturnWorkflowStatus.Approved)
            throw new InvalidOperationException($"Only Approved sales returns can be completed (current: {Status}).");

        Status = ReturnWorkflowStatus.Completed;
    }

    public void Cancel()
    {
        if (Status is ReturnWorkflowStatus.Completed or ReturnWorkflowStatus.Cancelled)
            throw new InvalidOperationException($"Cannot cancel SalesReturn in {Status} status.");

        Status = ReturnWorkflowStatus.Cancelled;
    }
}
