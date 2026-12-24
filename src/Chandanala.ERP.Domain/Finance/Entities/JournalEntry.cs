using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class JournalEntry : AuditableEntity
{
    private readonly List<JournalEntryLine> _lines = new();

    private JournalEntry()
    {
    }

    public string VoucherNumber { get; private set; } = string.Empty;

    public DateOnly EntryDate { get; private set; }

    public Guid FinancialPeriodId { get; private set; }

    public string SourceModule { get; private set; } = string.Empty;

    public Guid? SourceEntityId { get; private set; }

    public string Narration { get; private set; } = string.Empty;

    public JournalEntryStatus Status { get; private set; } = JournalEntryStatus.Draft;

    public Guid? ReversedEntryId { get; private set; }

    public DateTimeOffset? PostedAt { get; private set; }

    public string? PostedBy { get; private set; }

    public IReadOnlyCollection<JournalEntryLine> Lines => _lines.AsReadOnly();

    public static JournalEntry Create(
        string voucherNumber,
        DateOnly entryDate,
        Guid financialPeriodId,
        string sourceModule,
        string narration,
        Guid? sourceEntityId = null)
    {
        if (string.IsNullOrWhiteSpace(voucherNumber))
            throw new ArgumentException("VoucherNumber is required.", nameof(voucherNumber));

        if (financialPeriodId == Guid.Empty)
            throw new ArgumentException("FinancialPeriodId is required.", nameof(financialPeriodId));

        if (string.IsNullOrWhiteSpace(sourceModule))
            throw new ArgumentException("SourceModule is required.", nameof(sourceModule));

        if (string.IsNullOrWhiteSpace(narration))
            throw new ArgumentException("Narration is required.", nameof(narration));

        return new JournalEntry
        {
            VoucherNumber = voucherNumber.Trim(),
            EntryDate = entryDate,
            FinancialPeriodId = financialPeriodId,
            SourceModule = sourceModule.Trim(),
            SourceEntityId = sourceEntityId,
            Narration = narration.Trim(),
            Status = JournalEntryStatus.Draft
        };
    }

    public JournalEntryLine AddLine(
        Guid accountId,
        decimal debitAmount,
        decimal creditAmount,
        PartyType? partyType = null,
        Guid? partyId = null,
        string? description = null)
    {
        if (Status != JournalEntryStatus.Draft)
            throw new InvalidOperationException("Cannot add lines to a journal entry that is not in Draft status.");

        var line = JournalEntryLine.Create(
            Id,
            accountId,
            debitAmount,
            creditAmount,
            partyType,
            partyId,
            description);

        _lines.Add(line);
        return line;
    }

    public void Post(TimeProvider timeProvider, string postedBy, bool isPeriodClosed = false)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (string.IsNullOrWhiteSpace(postedBy))
            throw new ArgumentException("PostedBy is required.", nameof(postedBy));

        if (Status != JournalEntryStatus.Draft)
            throw new InvalidOperationException($"Only Draft journal entries can be posted (current status: {Status}).");

        if (isPeriodClosed)
            throw new InvalidOperationException("Cannot post into a closed financial period.");

        if (_lines.Count < 2)
            throw new InvalidOperationException("A journal entry must have at least 2 lines to be posted.");

        var totalDebit = _lines.Sum(l => l.DebitAmount);
        var totalCredit = _lines.Sum(l => l.CreditAmount);

        if (totalDebit <= 0m || totalDebit != totalCredit)
            throw new InvalidOperationException(
                $"Journal entry is unbalanced (Debit: {totalDebit:N2}, Credit: {totalCredit:N2}).");

        Status = JournalEntryStatus.Posted;
        PostedAt = timeProvider.GetUtcNow();
        PostedBy = postedBy.Trim();
    }

    public void Post(TimeProvider timeProvider, string postedBy, FinancialPeriod period)
    {
        ArgumentNullException.ThrowIfNull(period);

        if (period.Id != FinancialPeriodId)
            throw new InvalidOperationException("Provided FinancialPeriod does not match FinancialPeriodId.");

        Post(timeProvider, postedBy, period.IsClosed);
    }

    public JournalEntry CreateReversal(
        string reversalVoucherNumber,
        DateOnly reversalDate,
        Guid reversalPeriodId,
        string narration,
        TimeProvider timeProvider,
        string postedBy,
        bool isReversalPeriodClosed = false)
    {
        if (Status != JournalEntryStatus.Posted)
            throw new InvalidOperationException("Only a Posted journal entry can be reversed.");

        var reversal = Create(
            reversalVoucherNumber,
            reversalDate,
            reversalPeriodId,
            SourceModule,
            narration,
            SourceEntityId);

        reversal.ReversedEntryId = Id;

        foreach (var line in _lines)
        {
            reversal.AddLine(
                line.AccountId,
                debitAmount: line.CreditAmount,
                creditAmount: line.DebitAmount,
                line.PartyType,
                line.PartyId,
                line.Description);
        }

        reversal.Post(timeProvider, postedBy, isReversalPeriodClosed);
        Status = JournalEntryStatus.Reversed;

        return reversal;
    }
}
