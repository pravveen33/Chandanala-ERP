using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class JournalEntryLine : AuditableEntity
{
    private JournalEntryLine()
    {
    }

    public Guid JournalEntryId { get; private set; }

    public Guid AccountId { get; private set; }

    public decimal DebitAmount { get; private set; }

    public decimal CreditAmount { get; private set; }

    public PartyType? PartyType { get; private set; }

    public Guid? PartyId { get; private set; }

    public string? Description { get; private set; }

    internal static JournalEntryLine Create(
        Guid journalEntryId,
        Guid accountId,
        decimal debitAmount,
        decimal creditAmount,
        PartyType? partyType = null,
        Guid? partyId = null,
        string? description = null)
    {
        if (accountId == Guid.Empty)
            throw new ArgumentException("AccountId is required.", nameof(accountId));

        if (debitAmount < 0m)
            throw new ArgumentOutOfRangeException(nameof(debitAmount), "Debit amount cannot be negative.");

        if (creditAmount < 0m)
            throw new ArgumentOutOfRangeException(nameof(creditAmount), "Credit amount cannot be negative.");

        var hasDebit = debitAmount > 0m;
        var hasCredit = creditAmount > 0m;
        if (hasDebit == hasCredit)
            throw new ArgumentException("Exactly one of DebitAmount or CreditAmount must be greater than zero.");

        if ((partyType is null) != (partyId is null))
            throw new ArgumentException("PartyType and PartyId must both be provided or both be null.");

        return new JournalEntryLine
        {
            JournalEntryId = journalEntryId,
            AccountId = accountId,
            DebitAmount = debitAmount,
            CreditAmount = creditAmount,
            PartyType = partyType,
            PartyId = partyId,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim()
        };
    }
}
