using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class DebitNote : AuditableEntity
{
    private readonly List<DebitNoteItem> _items = new();

    private DebitNote()
    {
    }

    public string DebitNoteNumber { get; private set; } = string.Empty;

    public Guid SupplierId { get; private set; }

    public NoteDocumentCategory DocumentCategory { get; private set; }

    public NoteWorkflowStatus Status { get; private set; } = NoteWorkflowStatus.Draft;

    public string? ReferenceInvoiceNumber { get; private set; }

    public DateOnly NoteDate { get; private set; }

    public decimal TotalAmount { get; private set; }

    public decimal SettledAmount { get; private set; }

    public Guid? LinkedStockAdjustmentId { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public string? ApprovedBy { get; private set; }

    public DateTimeOffset? ApprovedAtUtc { get; private set; }

    public Guid? LinkedJournalEntryId { get; private set; }

    public IReadOnlyCollection<DebitNoteItem> Items => _items.AsReadOnly();

    public static DebitNote Create(
        string debitNoteNumber,
        Guid supplierId,
        NoteDocumentCategory documentCategory,
        DateOnly noteDate,
        decimal totalAmount,
        string reason,
        string? referenceInvoiceNumber = null)
    {
        if (string.IsNullOrWhiteSpace(debitNoteNumber))
            throw new ArgumentException("DebitNoteNumber is required.", nameof(debitNoteNumber));

        if (supplierId == Guid.Empty)
            throw new ArgumentException("SupplierId is required for supplier DebitNote.", nameof(supplierId));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Reason is required.", nameof(reason));

        if (totalAmount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(totalAmount), "TotalAmount must be greater than zero.");

        return new DebitNote
        {
            DebitNoteNumber = debitNoteNumber.Trim(),
            SupplierId = supplierId,
            DocumentCategory = documentCategory,
            Status = NoteWorkflowStatus.Draft,
            ReferenceInvoiceNumber = string.IsNullOrWhiteSpace(referenceInvoiceNumber) ? null : referenceInvoiceNumber.Trim(),
            NoteDate = noteDate,
            TotalAmount = totalAmount,
            SettledAmount = 0m,
            LinkedStockAdjustmentId = null,
            Reason = reason.Trim()
        };
    }

    public DebitNoteItem AddItem(
        Guid medicineId,
        Guid? batchId,
        string? batchNumber,
        decimal quantity,
        decimal unitRate,
        decimal gstAmount,
        decimal lineTotal)
    {
        if (Status != NoteWorkflowStatus.Draft)
            throw new InvalidOperationException($"Cannot modify items when DebitNote is in {Status} status.");

        var item = DebitNoteItem.Create(Id, medicineId, batchId, batchNumber, quantity, unitRate, gstAmount, lineTotal);
        _items.Add(item);
        return item;
    }

    public void SubmitForApproval()
    {
        if (Status != NoteWorkflowStatus.Draft)
            throw new InvalidOperationException($"Only Draft debit notes can be submitted for approval (current: {Status}).");

        Status = NoteWorkflowStatus.PendingApproval;
    }

    public void Approve(string approvedBy, DateTimeOffset approvedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(approvedBy))
            throw new ArgumentException("Approver identity is required.", nameof(approvedBy));

        if (Status != NoteWorkflowStatus.PendingApproval)
            throw new InvalidOperationException($"Only PendingApproval debit notes can be approved (current: {Status}).");

        Status = NoteWorkflowStatus.Approved;
        ApprovedBy = approvedBy.Trim();
        ApprovedAtUtc = approvedAtUtc;
    }

    public void MarkPendingSettlement()
    {
        if (Status != NoteWorkflowStatus.Approved)
            throw new InvalidOperationException($"Only Approved debit notes can transition to PendingSettlement (current: {Status}).");

        Status = NoteWorkflowStatus.PendingSettlement;
    }

    public void RecordSettlement(decimal amount)
    {
        if (Status is not (NoteWorkflowStatus.Approved
            or NoteWorkflowStatus.PendingSettlement
            or NoteWorkflowStatus.PartiallySettled))
        {
            throw new InvalidOperationException($"Cannot record settlement in {Status} status.");
        }

        if (amount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(amount), "Settlement amount must be greater than zero.");

        if (SettledAmount + amount > TotalAmount)
            throw new InvalidOperationException("Settlement amount exceeds remaining debit note balance.");

        SettledAmount += amount;
        Status = SettledAmount == TotalAmount
            ? NoteWorkflowStatus.Completed
            : NoteWorkflowStatus.PartiallySettled;
    }

    public void LinkStockAdjustment(Guid stockAdjustmentId)
    {
        if (stockAdjustmentId == Guid.Empty)
            throw new ArgumentException("StockAdjustmentId is required.", nameof(stockAdjustmentId));

        if (Status is NoteWorkflowStatus.Draft or NoteWorkflowStatus.PendingApproval or NoteWorkflowStatus.Cancelled)
            throw new InvalidOperationException($"Cannot link stock adjustment in {Status} status.");

        LinkedStockAdjustmentId = stockAdjustmentId;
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
        if (SettledAmount > 0m || Status is NoteWorkflowStatus.PartiallySettled or NoteWorkflowStatus.Completed)
            throw new InvalidOperationException("Cannot cancel a debit note after settlement has started or completed.");

        if (Status == NoteWorkflowStatus.Cancelled)
            throw new InvalidOperationException("Debit note is already cancelled.");

        Status = NoteWorkflowStatus.Cancelled;
        if (!string.IsNullOrWhiteSpace(reason))
        {
            Reason = $"{Reason} [Cancelled: {reason.Trim()}]";
        }
    }
}
