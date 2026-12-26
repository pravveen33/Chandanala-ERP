using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Operations.Entities;

namespace Chandanala.ERP.Domain.Procurement.Entities;

public sealed class PurchaseReturn : AuditableEntity
{
    private readonly List<PurchaseReturnItem> _items = new();

    private PurchaseReturn()
    {
    }

    public string ReturnNumber { get; private set; } = string.Empty;

    public Guid OriginalPurchaseId { get; private set; }

    public string OriginalInvoiceNumber { get; private set; } = string.Empty;

    public Guid SupplierId { get; private set; }

    public DateOnly ReturnDate { get; private set; }

    public decimal TotalAmount { get; private set; }

    public ReturnWorkflowStatus Status { get; private set; } = ReturnWorkflowStatus.Draft;

    public string Reason { get; private set; } = string.Empty;

    public string? ApprovedBy { get; private set; }

    public DateTimeOffset? ApprovedAtUtc { get; private set; }

    public Guid? LinkedCreditNoteId { get; private set; }

    public IReadOnlyCollection<PurchaseReturnItem> Items => _items.AsReadOnly();

    public static PurchaseReturn Create(
        string returnNumber,
        Guid originalPurchaseId,
        string originalInvoiceNumber,
        Guid supplierId,
        DateOnly returnDate,
        decimal totalAmount,
        string reason)
    {
        if (string.IsNullOrWhiteSpace(returnNumber))
            throw new ArgumentException("ReturnNumber is required.", nameof(returnNumber));

        if (originalPurchaseId == Guid.Empty)
            throw new ArgumentException("OriginalPurchaseId is required.", nameof(originalPurchaseId));

        if (string.IsNullOrWhiteSpace(originalInvoiceNumber))
            throw new ArgumentException("OriginalInvoiceNumber is required.", nameof(originalInvoiceNumber));

        if (supplierId == Guid.Empty)
            throw new ArgumentException("SupplierId is required.", nameof(supplierId));

        if (totalAmount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(totalAmount), "TotalAmount must be greater than zero.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Reason is required.", nameof(reason));

        return new PurchaseReturn
        {
            ReturnNumber = returnNumber.Trim(),
            OriginalPurchaseId = originalPurchaseId,
            OriginalInvoiceNumber = originalInvoiceNumber.Trim(),
            SupplierId = supplierId,
            ReturnDate = returnDate,
            TotalAmount = totalAmount,
            Reason = reason.Trim(),
            Status = ReturnWorkflowStatus.Draft,
            LinkedCreditNoteId = null
        };
    }

    public PurchaseReturnItem AddItem(
        Guid medicineId,
        Guid batchId,
        string batchNumber,
        decimal quantity,
        decimal unitRate,
        decimal gstAmount,
        decimal lineTotal)
    {
        if (Status != ReturnWorkflowStatus.Draft)
            throw new InvalidOperationException($"Cannot modify items when PurchaseReturn is in {Status} status.");

        var item = PurchaseReturnItem.Create(Id, medicineId, batchId, batchNumber, quantity, unitRate, gstAmount, lineTotal);
        _items.Add(item);
        return item;
    }

    public void SubmitForApproval()
    {
        if (Status != ReturnWorkflowStatus.Draft)
            throw new InvalidOperationException($"Only Draft purchase returns can be submitted for approval (current: {Status}).");

        Status = ReturnWorkflowStatus.PendingApproval;
    }

    public void Approve(string approvedBy, DateTimeOffset approvedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(approvedBy))
            throw new ArgumentException("Approver identity is required.", nameof(approvedBy));

        if (Status != ReturnWorkflowStatus.PendingApproval)
            throw new InvalidOperationException($"Only PendingApproval purchase returns can be approved (current: {Status}).");

        Status = ReturnWorkflowStatus.Approved;
        ApprovedBy = approvedBy.Trim();
        ApprovedAtUtc = approvedAtUtc;
    }

    public void LinkCreditNote(Guid creditNoteId)
    {
        if (creditNoteId == Guid.Empty)
            throw new ArgumentException("CreditNoteId is required.", nameof(creditNoteId));

        if (Status is not (ReturnWorkflowStatus.Approved or ReturnWorkflowStatus.Completed))
            throw new InvalidOperationException("PurchaseReturn must be Approved before linking a CreditNote.");

        LinkedCreditNoteId = creditNoteId;
    }

    public void Complete()
    {
        if (Status != ReturnWorkflowStatus.Approved)
            throw new InvalidOperationException($"Only Approved purchase returns can be completed (current: {Status}).");

        Status = ReturnWorkflowStatus.Completed;
    }

    public void Cancel()
    {
        if (Status is ReturnWorkflowStatus.Completed or ReturnWorkflowStatus.Cancelled)
            throw new InvalidOperationException($"Cannot cancel PurchaseReturn in {Status} status.");

        Status = ReturnWorkflowStatus.Cancelled;
    }
}
