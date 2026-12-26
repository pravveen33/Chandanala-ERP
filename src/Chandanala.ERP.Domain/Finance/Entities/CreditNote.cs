using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class CreditNote : AuditableEntity
{
    private readonly List<CreditNoteItem> _items = new();

    private CreditNote()
    {
    }

    public string CreditNoteNumber { get; private set; } = string.Empty;

    public CreditNoteType CreditNoteType { get; private set; }

    public NoteDocumentCategory DocumentCategory { get; private set; }

    public NoteWorkflowStatus Status { get; private set; } = NoteWorkflowStatus.Draft;

    public Guid? CustomerId { get; private set; }

    public Guid? SupplierId { get; private set; }

    public string? ReferenceInvoiceNumber { get; private set; }

    public DateOnly NoteDate { get; private set; }

    public decimal TotalAmount { get; private set; }

    public decimal SettledAmount { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public string? ApprovedBy { get; private set; }

    public DateTimeOffset? ApprovedAtUtc { get; private set; }

    public Guid? LinkedJournalEntryId { get; private set; }

    public IReadOnlyCollection<CreditNoteItem> Items => _items.AsReadOnly();

    public static CreditNote Create(
        string creditNoteNumber,
        CreditNoteType creditNoteType,
        NoteDocumentCategory documentCategory,
        DateOnly noteDate,
        decimal totalAmount,
        string reason,
        Guid? customerId = null,
        Guid? supplierId = null,
        string? referenceInvoiceNumber = null)
    {
        if (string.IsNullOrWhiteSpace(creditNoteNumber))
            throw new ArgumentException("CreditNoteNumber is required.", nameof(creditNoteNumber));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Reason is required.", nameof(reason));

        if (totalAmount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(totalAmount), "TotalAmount must be greater than zero.");

        var hasCustomer = customerId.HasValue && customerId.Value != Guid.Empty;
        var hasSupplier = supplierId.HasValue && supplierId.Value != Guid.Empty;
        if (hasCustomer == hasSupplier)
        {
            throw new ArgumentException(
                "Exactly one of CustomerId or SupplierId must be provided.",
                hasCustomer ? nameof(supplierId) : nameof(customerId));
        }

        return new CreditNote
        {
            CreditNoteNumber = creditNoteNumber.Trim(),
            CreditNoteType = creditNoteType,
            DocumentCategory = documentCategory,
            Status = NoteWorkflowStatus.Draft,
            CustomerId = hasCustomer ? customerId : null,
            SupplierId = hasSupplier ? supplierId : null,
            ReferenceInvoiceNumber = string.IsNullOrWhiteSpace(referenceInvoiceNumber) ? null : referenceInvoiceNumber.Trim(),
            NoteDate = noteDate,
            TotalAmount = totalAmount,
            SettledAmount = 0m,
            Reason = reason.Trim()
        };
    }

    public CreditNoteItem AddItem(
        Guid medicineId,
        Guid? batchId,
        string? batchNumber,
        decimal quantity,
        decimal unitRate,
        decimal gstAmount,
        decimal lineTotal)
    {
        if (Status != NoteWorkflowStatus.Draft)
            throw new InvalidOperationException($"Cannot modify items when CreditNote is in {Status} status.");

        var item = CreditNoteItem.Create(Id, medicineId, batchId, batchNumber, quantity, unitRate, gstAmount, lineTotal);
        _items.Add(item);
        return item;
    }

    public void SubmitForApproval()
    {
        if (Status != NoteWorkflowStatus.Draft)
            throw new InvalidOperationException($"Only Draft credit notes can be submitted for approval (current: {Status}).");

        Status = NoteWorkflowStatus.PendingApproval;
    }

    public void Approve(string approvedBy, DateTimeOffset approvedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(approvedBy))
            throw new ArgumentException("Approver identity is required.", nameof(approvedBy));

        if (Status != NoteWorkflowStatus.PendingApproval)
            throw new InvalidOperationException($"Only PendingApproval credit notes can be approved (current: {Status}).");

        Status = NoteWorkflowStatus.Approved;
        ApprovedBy = approvedBy.Trim();
        ApprovedAtUtc = approvedAtUtc;
    }

    public void MarkPendingSettlement()
    {
        if (Status != NoteWorkflowStatus.Approved)
            throw new InvalidOperationException($"Only Approved credit notes can transition to PendingSettlement (current: {Status}).");

        if (!SupplierId.HasValue)
            throw new InvalidOperationException("PendingSettlement applies only to supplier credit notes.");

        Status = NoteWorkflowStatus.PendingSettlement;
    }

    public void MarkPendingCollection()
    {
        if (Status != NoteWorkflowStatus.Approved)
            throw new InvalidOperationException($"Only Approved credit notes can transition to PendingCollection (current: {Status}).");

        if (!CustomerId.HasValue)
            throw new InvalidOperationException("PendingCollection applies only to customer credit notes.");

        Status = NoteWorkflowStatus.PendingCollection;
    }

    public void RecordSettlement(decimal amount)
    {
        if (Status is not (NoteWorkflowStatus.Approved
            or NoteWorkflowStatus.PendingSettlement
            or NoteWorkflowStatus.PendingCollection
            or NoteWorkflowStatus.PartiallySettled
            or NoteWorkflowStatus.PartiallyCollected))
        {
            throw new InvalidOperationException($"Cannot record settlement in {Status} status.");
        }

        if (amount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(amount), "Settlement amount must be greater than zero.");

        if (SettledAmount + amount > TotalAmount)
            throw new InvalidOperationException("Settlement amount exceeds remaining credit note balance.");

        SettledAmount += amount;

        if (SettledAmount == TotalAmount)
        {
            Status = NoteWorkflowStatus.Completed;
        }
        else
        {
            Status = SupplierId.HasValue
                ? NoteWorkflowStatus.PartiallySettled
                : NoteWorkflowStatus.PartiallyCollected;
        }
    }

    public void LinkJournalEntry(Guid journalEntryId)
    {
        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("JournalEntryId is required.", nameof(journalEntryId));

        if (Status is NoteWorkflowStatus.Draft or NoteWorkflowStatus.PendingApproval or NoteWorkflowStatus.Cancelled)
            throw new InvalidOperationException($"Cannot link journal entry in {Status} status.");

        LinkedJournalEntryId = journalEntryId;
    }

    public void Cancel(string? reason = null)
    {
        if (SettledAmount > 0m || Status is NoteWorkflowStatus.PartiallySettled or NoteWorkflowStatus.PartiallyCollected or NoteWorkflowStatus.Completed)
            throw new InvalidOperationException("Cannot cancel a credit note after settlement has started or completed.");

        if (Status == NoteWorkflowStatus.Cancelled)
            throw new InvalidOperationException("Credit note is already cancelled.");

        Status = NoteWorkflowStatus.Cancelled;
        if (!string.IsNullOrWhiteSpace(reason))
        {
            Reason = $"{Reason} [Cancelled: {reason.Trim()}]";
        }
    }
}
