using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class CommitmentPayment : AuditableEntity
{
    private CommitmentPayment()
    {
    }

    public Guid InstalmentId { get; private set; }

    public DateOnly PaymentDate { get; private set; }

    public decimal Amount { get; private set; }

    public CommitmentPaymentMode PaymentMode { get; private set; }

    public string? TransactionRef { get; private set; }

    public string? ReceiptNumber { get; private set; }

    public string? CollectionPerson { get; private set; }

    public string? AttachmentPath { get; private set; }

    public string? Remarks { get; private set; }

    public Guid? JournalEntryId { get; private set; }

    public string? ConfirmedBy { get; private set; }

    public DateTimeOffset? ConfirmedAt { get; private set; }

    public static CommitmentPayment Create(
        Guid instalmentId,
        DateOnly paymentDate,
        decimal amount,
        CommitmentPaymentMode paymentMode,
        string? transactionRef = null,
        string? receiptNumber = null,
        string? collectionPerson = null,
        string? attachmentPath = null,
        string? remarks = null)
    {
        if (instalmentId == Guid.Empty)
            throw new ArgumentException("InstalmentId is required.", nameof(instalmentId));

        if (amount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(amount), "Amount must be greater than zero.");

        return new CommitmentPayment
        {
            InstalmentId = instalmentId,
            PaymentDate = paymentDate,
            Amount = amount,
            PaymentMode = paymentMode,
            TransactionRef = string.IsNullOrWhiteSpace(transactionRef) ? null : transactionRef.Trim(),
            ReceiptNumber = string.IsNullOrWhiteSpace(receiptNumber) ? null : receiptNumber.Trim(),
            CollectionPerson = string.IsNullOrWhiteSpace(collectionPerson) ? null : collectionPerson.Trim(),
            AttachmentPath = string.IsNullOrWhiteSpace(attachmentPath) ? null : attachmentPath.Trim(),
            Remarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim()
        };
    }

    public void Confirm(string confirmedBy, TimeProvider timeProvider, Guid? journalEntryId = null)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (string.IsNullOrWhiteSpace(confirmedBy))
            throw new ArgumentException("ConfirmedBy is required.", nameof(confirmedBy));

        if (ConfirmedAt is not null)
            throw new InvalidOperationException("Commitment payment is already confirmed.");

        if (string.IsNullOrWhiteSpace(ReceiptNumber) &&
            string.IsNullOrWhiteSpace(TransactionRef) &&
            string.IsNullOrWhiteSpace(AttachmentPath))
        {
            throw new InvalidOperationException("At least one of ReceiptNumber, TransactionRef, or AttachmentPath is required to confirm payment.");
        }

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("JournalEntryId cannot be empty.", nameof(journalEntryId));

        ConfirmedBy = confirmedBy.Trim();
        ConfirmedAt = timeProvider.GetUtcNow();
        JournalEntryId = journalEntryId;
    }
}
