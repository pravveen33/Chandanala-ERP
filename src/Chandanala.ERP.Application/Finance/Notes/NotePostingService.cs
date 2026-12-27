using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Abstractions.Security;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Finance.Notes;

public sealed class NotePostingService : INotePostingService
{
    public const string AccountsReceivableCode = "1200";
    public const string AccountsPayableCode = "2100";
    public const string DefaultSalesReturnAccountCode = "4010";
    public const string DefaultPurchaseReturnAccountCode = "5010";
    public const string DefaultOutputGstAccountCode = "2201";
    public const string DefaultInputGstAccountCode = "1301";

    private readonly IFinanceDbContext _financeDb;
    private readonly ICurrentUserService _currentUser;
    private readonly TimeProvider _timeProvider;

    public NotePostingService(
        IFinanceDbContext financeDb,
        ICurrentUserService currentUser,
        TimeProvider timeProvider)
    {
        _financeDb = financeDb ?? throw new ArgumentNullException(nameof(financeDb));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<PostNoteResult> PostCreditNoteAsync(
        PostCreditNoteRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.CreditNoteId == Guid.Empty)
            throw new ArgumentException("CreditNoteId is required.", nameof(request));

        var actor = RequireAuthenticatedActor();

        var note = await _financeDb.CreditNotes
            .Include(n => n.Items)
            .FirstOrDefaultAsync(n => n.Id == request.CreditNoteId, ct)
            ?? throw new InvalidOperationException($"Credit note '{request.CreditNoteId}' was not found.");

        EnsureApprovedAndSeparated(
            note.Status,
            note.LinkedJournalEntryId,
            note.ApprovedBy,
            actor,
            note.CreditNoteNumber);

        var period = await ResolveOpenPeriodAsync(note.NoteDate, ct);
        var accountsByCode = await LoadActiveAccountsByCodeAsync(ct);
        var categoryTag = FormatCategoryTag(note.DocumentCategory);

        var narration = string.IsNullOrWhiteSpace(request.Narration)
            ? $"{categoryTag} Credit Note {note.CreditNoteNumber}: {note.Reason}"
            : $"{categoryTag} {request.Narration.Trim()}";

        var journalEntry = JournalEntry.Create(
            voucherNumber: $"JE-{note.CreditNoteNumber}",
            entryDate: note.NoteDate,
            financialPeriodId: period.Id,
            sourceModule: "FinanceNotes",
            narration: narration,
            sourceEntityId: note.Id);

        var gstAmount = note.DocumentCategory == NoteDocumentCategory.GstStatutory
            ? note.Items.Sum(i => i.GstAmount)
            : 0m;

        if (gstAmount >= note.TotalAmount)
            gstAmount = 0m;

        var taxableAmount = note.TotalAmount - gstAmount;

        if (note.CustomerId is { } customerId && customerId != Guid.Empty)
        {
            var arAccount = ResolveActiveAccount(accountsByCode, AccountsReceivableCode, "Accounts Receivable");
            var contraCode = string.IsNullOrWhiteSpace(request.ContraAccountCode)
                ? DefaultSalesReturnAccountCode
                : request.ContraAccountCode.Trim();
            var contraAccount = ResolveActiveAccount(accountsByCode, contraCode, "Sales Return / Adjustment");

            journalEntry.AddLine(
                contraAccount.Id,
                debitAmount: taxableAmount,
                creditAmount: 0m,
                description: $"{categoryTag} {note.CreditNoteNumber}");

            if (gstAmount > 0m)
            {
                var gstCode = string.IsNullOrWhiteSpace(request.GstAccountCode)
                    ? DefaultOutputGstAccountCode
                    : request.GstAccountCode.Trim();
                var gstAccount = ResolveActiveAccount(accountsByCode, gstCode, "Output GST");
                journalEntry.AddLine(
                    gstAccount.Id,
                    debitAmount: gstAmount,
                    creditAmount: 0m,
                    description: $"GST reversal {note.CreditNoteNumber}");
            }

            journalEntry.AddLine(
                arAccount.Id,
                debitAmount: 0m,
                creditAmount: note.TotalAmount,
                partyType: PartyType.Customer,
                partyId: customerId,
                description: $"{categoryTag} {note.CreditNoteNumber}");
        }
        else if (note.SupplierId is { } supplierId && supplierId != Guid.Empty)
        {
            var apAccount = ResolveActiveAccount(accountsByCode, AccountsPayableCode, "Accounts Payable");
            var contraCode = string.IsNullOrWhiteSpace(request.ContraAccountCode)
                ? DefaultPurchaseReturnAccountCode
                : request.ContraAccountCode.Trim();
            var contraAccount = ResolveActiveAccount(accountsByCode, contraCode, "Purchase Return / Claim");

            journalEntry.AddLine(
                apAccount.Id,
                debitAmount: note.TotalAmount,
                creditAmount: 0m,
                partyType: PartyType.Supplier,
                partyId: supplierId,
                description: $"{categoryTag} {note.CreditNoteNumber}");

            journalEntry.AddLine(
                contraAccount.Id,
                debitAmount: 0m,
                creditAmount: taxableAmount,
                description: $"{categoryTag} {note.CreditNoteNumber}");

            if (gstAmount > 0m)
            {
                var gstCode = string.IsNullOrWhiteSpace(request.GstAccountCode)
                    ? DefaultInputGstAccountCode
                    : request.GstAccountCode.Trim();
                var gstAccount = ResolveActiveAccount(accountsByCode, gstCode, "Input GST");
                journalEntry.AddLine(
                    gstAccount.Id,
                    debitAmount: 0m,
                    creditAmount: gstAmount,
                    description: $"GST ITC reversal {note.CreditNoteNumber}");
            }
        }
        else
        {
            throw new InvalidOperationException(
                $"Credit note '{note.CreditNoteNumber}' must specify either CustomerId or SupplierId.");
        }

        journalEntry.Post(_timeProvider, actor, period);

        _financeDb.JournalEntries.Add(journalEntry);
        _financeDb.JournalEntryLines.AddRange(journalEntry.Lines);
        note.LinkJournalEntry(journalEntry.Id);

        if (note.SupplierId.HasValue)
            note.MarkPendingSettlement();
        else
            note.MarkPendingCollection();

        await _financeDb.SaveChangesAsync(ct);

        return new PostNoteResult(
            note.Id,
            note.CreditNoteNumber,
            journalEntry.Id,
            note.TotalAmount,
            note.DocumentCategory,
            note.Status);
    }

    public async Task<PostNoteResult> PostDebitNoteAsync(
        PostDebitNoteRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.DebitNoteId == Guid.Empty)
            throw new ArgumentException("DebitNoteId is required.", nameof(request));

        var actor = RequireAuthenticatedActor();

        var note = await _financeDb.DebitNotes
            .Include(n => n.Items)
            .FirstOrDefaultAsync(n => n.Id == request.DebitNoteId, ct)
            ?? throw new InvalidOperationException($"Debit note '{request.DebitNoteId}' was not found.");

        if (note.SupplierId == Guid.Empty)
            throw new InvalidOperationException($"Debit note '{note.DebitNoteNumber}' must have a valid SupplierId.");

        EnsureApprovedAndSeparated(
            note.Status,
            note.LinkedJournalEntryId,
            note.ApprovedBy,
            actor,
            note.DebitNoteNumber);

        var period = await ResolveOpenPeriodAsync(note.NoteDate, ct);
        var accountsByCode = await LoadActiveAccountsByCodeAsync(ct);
        var categoryTag = FormatCategoryTag(note.DocumentCategory);

        var narration = string.IsNullOrWhiteSpace(request.Narration)
            ? $"{categoryTag} Supplier Debit Note {note.DebitNoteNumber}: {note.Reason}"
            : $"{categoryTag} {request.Narration.Trim()}";

        var journalEntry = JournalEntry.Create(
            voucherNumber: $"JE-{note.DebitNoteNumber}",
            entryDate: note.NoteDate,
            financialPeriodId: period.Id,
            sourceModule: "FinanceNotes",
            narration: narration,
            sourceEntityId: note.Id);

        var gstAmount = note.DocumentCategory == NoteDocumentCategory.GstStatutory
            ? note.Items.Sum(i => i.GstAmount)
            : 0m;

        if (gstAmount >= note.TotalAmount)
            gstAmount = 0m;

        var taxableAmount = note.TotalAmount - gstAmount;

        var apAccount = ResolveActiveAccount(accountsByCode, AccountsPayableCode, "Accounts Payable");
        var contraCode = string.IsNullOrWhiteSpace(request.ContraAccountCode)
            ? DefaultPurchaseReturnAccountCode
            : request.ContraAccountCode.Trim();
        var contraAccount = ResolveActiveAccount(accountsByCode, contraCode, "Purchase Claim / Adjustment");

        journalEntry.AddLine(
            apAccount.Id,
            debitAmount: note.TotalAmount,
            creditAmount: 0m,
            partyType: PartyType.Supplier,
            partyId: note.SupplierId,
            description: $"{categoryTag} {note.DebitNoteNumber}");

        journalEntry.AddLine(
            contraAccount.Id,
            debitAmount: 0m,
            creditAmount: taxableAmount,
            description: $"{categoryTag} {note.DebitNoteNumber}");

        if (gstAmount > 0m)
        {
            var gstCode = string.IsNullOrWhiteSpace(request.GstAccountCode)
                ? DefaultInputGstAccountCode
                : request.GstAccountCode.Trim();
            var gstAccount = ResolveActiveAccount(accountsByCode, gstCode, "Input GST");
            journalEntry.AddLine(
                gstAccount.Id,
                debitAmount: 0m,
                creditAmount: gstAmount,
                description: $"GST ITC adjustment {note.DebitNoteNumber}");
        }

        journalEntry.Post(_timeProvider, actor, period);

        _financeDb.JournalEntries.Add(journalEntry);
        _financeDb.JournalEntryLines.AddRange(journalEntry.Lines);
        note.LinkJournalEntry(journalEntry.Id);
        note.MarkPendingSettlement();

        await _financeDb.SaveChangesAsync(ct);

        return new PostNoteResult(
            note.Id,
            note.DebitNoteNumber,
            journalEntry.Id,
            note.TotalAmount,
            note.DocumentCategory,
            note.Status);
    }

    private static string FormatCategoryTag(NoteDocumentCategory category) => category switch
    {
        NoteDocumentCategory.GstStatutory => "[GST Statutory]",
        NoteDocumentCategory.InternalCommercial => "[Internal Commercial]",
        _ => $"[{category}]"
    };

    private string RequireAuthenticatedActor()
    {
        if (!_currentUser.IsAuthenticated)
            throw new UnauthorizedAccessException("An authenticated user is required to post notes.");

        var actor = !string.IsNullOrWhiteSpace(_currentUser.UserName)
            ? _currentUser.UserName.Trim()
            : _currentUser.UserId?.Trim();

        if (string.IsNullOrWhiteSpace(actor))
            throw new UnauthorizedAccessException("Authenticated user identity is missing.");

        return actor;
    }

    private void EnsureApprovedAndSeparated(
        NoteWorkflowStatus status,
        Guid? linkedJournalEntryId,
        string? approvedBy,
        string postedBy,
        string noteNumber)
    {
        if (linkedJournalEntryId is not null)
            throw new InvalidOperationException($"Note '{noteNumber}' is already posted to Journal Entry '{linkedJournalEntryId}'.");

        if (status != NoteWorkflowStatus.Approved)
        {
            throw new InvalidOperationException(
                $"Note '{noteNumber}' must be Approved before GL posting (current status: {status}).");
        }

        if (!string.IsNullOrWhiteSpace(approvedBy))
        {
            var approver = approvedBy.Trim();
            var matchesUserName = !string.IsNullOrWhiteSpace(_currentUser.UserName)
                && string.Equals(approver, _currentUser.UserName.Trim(), StringComparison.OrdinalIgnoreCase);
            var matchesUserId = !string.IsNullOrWhiteSpace(_currentUser.UserId)
                && string.Equals(approver, _currentUser.UserId.Trim(), StringComparison.OrdinalIgnoreCase);

            if (matchesUserName || matchesUserId || string.Equals(approver, postedBy.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Separation of duties violation: '{postedBy.Trim()}' cannot both approve and post note '{noteNumber}'.");
            }
        }
    }

    private async Task<FinancialPeriod> ResolveOpenPeriodAsync(DateOnly date, CancellationToken ct)
    {
        var period = await _financeDb.FinancialPeriods
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.StartDate <= date && p.EndDate >= date, ct)
            ?? throw new InvalidOperationException($"No financial period covers note date {date:yyyy-MM-dd}.");

        if (period.IsClosed)
            throw new InvalidOperationException($"Financial period '{period.Code}' is closed and cannot accept postings.");

        return period;
    }

    private async Task<Dictionary<string, ChartOfAccount>> LoadActiveAccountsByCodeAsync(CancellationToken ct)
    {
        var accounts = await _financeDb.ChartOfAccounts
            .AsNoTracking()
            .Where(a => a.IsActive)
            .ToListAsync(ct);

        return accounts.ToDictionary(a => a.Code, StringComparer.OrdinalIgnoreCase);
    }

    private static ChartOfAccount ResolveActiveAccount(
        IReadOnlyDictionary<string, ChartOfAccount> accountsByCode,
        string code,
        string label)
    {
        if (!accountsByCode.TryGetValue(code, out var account))
            throw new InvalidOperationException($"Required active GL account '{code}' ({label}) was not found.");

        return account;
    }
}
