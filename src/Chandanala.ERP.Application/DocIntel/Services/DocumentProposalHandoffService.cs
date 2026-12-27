using System.Text.Json;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Abstractions.Security;
using Chandanala.ERP.Application.Core.ModuleToggles;
using Chandanala.ERP.Application.DocIntel.Models;
using Chandanala.ERP.Domain.Core;
using Chandanala.ERP.Domain.DocIntel.Enums;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.DocIntel.Services;

public sealed class DocumentProposalHandoffService : IDocumentProposalHandoffService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IDocIntelDbContext _docIntelDb;
    private readonly IFinanceDbContext _financeDb;
    private readonly IModuleToggleService _moduleToggleService;
    private readonly ICurrentUserService _currentUser;
    private readonly TimeProvider _timeProvider;

    public DocumentProposalHandoffService(
        IDocIntelDbContext docIntelDb,
        IFinanceDbContext financeDb,
        IModuleToggleService moduleToggleService,
        ICurrentUserService currentUser,
        TimeProvider timeProvider)
    {
        _docIntelDb = docIntelDb ?? throw new ArgumentNullException(nameof(docIntelDb));
        _financeDb = financeDb ?? throw new ArgumentNullException(nameof(financeDb));
        _moduleToggleService = moduleToggleService ?? throw new ArgumentNullException(nameof(moduleToggleService));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<ExpenseProposalHandoffResult> HandOffExpenseProposalAsync(
        Guid proposalId,
        string handedOffBy,
        CancellationToken ct = default)
    {
        await _moduleToggleService.EnsureEnabledAsync(ModuleToggleCatalog.D9OptionalAI, ct);
        await _moduleToggleService.EnsureEnabledAsync(ModuleToggleCatalog.DocIntel, ct);

        if (proposalId == Guid.Empty)
            throw new ArgumentException("ProposalId is required.", nameof(proposalId));

        if (!_currentUser.IsAuthenticated)
            throw new UnauthorizedAccessException("An authenticated user is required to hand off document proposals.");

        var actor = !string.IsNullOrWhiteSpace(_currentUser.UserName)
            ? _currentUser.UserName.Trim()
            : _currentUser.UserId?.Trim();

        if (string.IsNullOrWhiteSpace(actor))
            throw new UnauthorizedAccessException("Authenticated user identity is missing.");

        var proposal = await _docIntelDb.DocumentProposals
            .FirstOrDefaultAsync(p => p.Id == proposalId, ct)
            ?? throw new InvalidOperationException("Document proposal was not found.");

        if (IsCommitmentDocumentType(proposal.DocumentType))
        {
            throw new InvalidOperationException(
                $"Only Expense proposals can be handed off to the Expense Queue (proposal type: {proposal.DocumentType}).");
        }

        if (proposal.TargetEntityId is not null || proposal.Status == ProposalStatus.Executed)
        {
            throw new InvalidOperationException("Proposal has already been handed off.");
        }

        if (proposal.Status != ProposalStatus.Approved)
        {
            throw new InvalidOperationException(
                $"Proposal must be Approved before handoff (current status: {proposal.Status}).");
        }

        if (!string.IsNullOrWhiteSpace(proposal.ReviewedBy))
        {
            var reviewer = proposal.ReviewedBy.Trim();
            var matchesUserName = !string.IsNullOrWhiteSpace(_currentUser.UserName)
                && string.Equals(reviewer, _currentUser.UserName.Trim(), StringComparison.OrdinalIgnoreCase);
            var matchesUserId = !string.IsNullOrWhiteSpace(_currentUser.UserId)
                && string.Equals(reviewer, _currentUser.UserId.Trim(), StringComparison.OrdinalIgnoreCase);

            if (matchesUserName || matchesUserId || string.Equals(reviewer, actor, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Separation of duties violation: '{actor}' cannot both approve and hand off proposal '{proposal.Id}'.");
            }
        }

        var idempotencyMarker = $"DocIntelProposal:{proposal.Id}";
        var existingExpense = await _financeDb.ExpenseEntries
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Remarks == idempotencyMarker, ct);

        if (existingExpense is not null)
        {
            if (proposal.TargetEntityId is null || proposal.Status != ProposalStatus.Executed)
            {
                proposal.MarkExecuted("Finance.ExpenseEntry", existingExpense.Id, _timeProvider.GetUtcNow());
                await _docIntelDb.SaveChangesAsync(ct);
            }

            return new ExpenseProposalHandoffResult(
                ProposalId: proposal.Id,
                ExpenseEntryId: existingExpense.Id,
                ExpenseNumber: existingExpense.ExpenseNumber,
                TotalAmount: existingExpense.TotalAmount);
        }

        ExpenseProposalPayload payload;
        try
        {
            payload = JsonSerializer.Deserialize<ExpenseProposalPayload>(proposal.ProposedPayloadJson, JsonOptions)
                ?? throw new InvalidOperationException("Expense proposal payload is empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("Expense proposal payload could not be parsed.", ex);
        }

        var totalAmount = payload.TotalAmount?.NormalizedValue ?? 0m;
        if (totalAmount <= 0m)
        {
            throw new InvalidOperationException("Proposal TotalAmount must be greater than zero before handoff.");
        }

        var cgst = payload.CgstAmount?.NormalizedValue ?? 0m;
        var sgst = payload.SgstAmount?.NormalizedValue ?? 0m;
        var igst = payload.IgstAmount?.NormalizedValue ?? 0m;
        var taxable = payload.TaxableAmount?.NormalizedValue ?? (totalAmount - cgst - sgst - igst);

        if (taxable < 0m || taxable + cgst + sgst + igst != totalAmount)
        {
            throw new InvalidOperationException(
                "Proposal amounts are inconsistent (Taxable + CGST + SGST + IGST must equal TotalAmount).");
        }

        var gstTreatment = payload.GstTreatmentCandidate?.NormalizedValue ?? GstTreatment.NoGst;
        if (gstTreatment is GstTreatment.NoGst or GstTreatment.Exempt && (cgst > 0m || sgst > 0m || igst > 0m))
        {
            gstTreatment = GstTreatment.IneligibleItc;
        }

        var expenseAccountId = await ResolveExpenseAccountIdAsync(
            payload.SuggestedExpenseAccountCode?.NormalizedValue,
            ct);

        var now = _timeProvider.GetUtcNow();
        var expenseDate = payload.BillDate?.NormalizedValue ?? GetIstDate(now);
        var expenseNumber = await GenerateNextExpenseNumberAsync(expenseDate, ct);

        var doc = await _docIntelDb.Documents
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == proposal.DocumentId, ct);

        var paidTo = payload.VendorName?.NormalizedValue
            ?? payload.VendorName?.OriginalText
            ?? "Unknown Vendor";
        var billNumber = payload.BillNumber?.NormalizedValue ?? payload.BillNumber?.OriginalText;
        var description = string.IsNullOrWhiteSpace(billNumber)
            ? $"DocIntel handoff ({proposal.DocumentType})"
            : $"DocIntel handoff ({proposal.DocumentType}) · Bill {billNumber}";

        var entry = ExpenseEntry.Create(
            expenseNumber: expenseNumber,
            expenseDate: expenseDate,
            expenseAccountId: expenseAccountId,
            description: description,
            paidTo: paidTo,
            paymentMode: payload.PaymentModeCandidate?.NormalizedValue ?? ExpensePaymentMode.Cash,
            amountPaid: totalAmount,
            gstTreatment: gstTreatment,
            gstRatePercent: payload.GstRatePercent?.NormalizedValue ?? 0m,
            taxableAmount: taxable,
            cgstAmount: cgst,
            sgstAmount: sgst,
            igstAmount: igst,
            totalAmount: totalAmount,
            enteredBy: actor,
            billNumber: billNumber,
            supplierGstin: payload.SupplierGstin?.NormalizedValue,
            attachmentPath: doc?.StoragePath,
            remarks: idempotencyMarker);

        entry.SubmitForApproval();

        _financeDb.ExpenseEntries.Add(entry);
        await _financeDb.SaveChangesAsync(ct);

        proposal.MarkExecuted("Finance.ExpenseEntry", entry.Id, now);
        await _docIntelDb.SaveChangesAsync(ct);

        return new ExpenseProposalHandoffResult(
            ProposalId: proposal.Id,
            ExpenseEntryId: entry.Id,
            ExpenseNumber: entry.ExpenseNumber,
            TotalAmount: entry.TotalAmount);
    }

    private static bool IsCommitmentDocumentType(DocumentType documentType) => documentType is
        DocumentType.ChitReceipt
        or DocumentType.SagamReceipt
        or DocumentType.CorporationBill
        or DocumentType.ElectricityBill;

    private async Task<Guid> ResolveExpenseAccountIdAsync(string? suggestedCode, CancellationToken ct)
    {
        var expenseAccounts = await _financeDb.ChartOfAccounts
            .AsNoTracking()
            .Where(a => a.AccountType == AccountType.Expense && a.IsActive)
            .OrderBy(a => a.Code)
            .ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(suggestedCode))
        {
            var matched = expenseAccounts.FirstOrDefault(
                a => string.Equals(a.Code, suggestedCode.Trim(), StringComparison.OrdinalIgnoreCase));
            if (matched is not null)
            {
                return matched.Id;
            }
        }

        var fallback = expenseAccounts.FirstOrDefault();
        return fallback?.Id ?? throw new InvalidOperationException("No active Expense account exists in Chart of Accounts.");
    }

    private async Task<string> GenerateNextExpenseNumberAsync(DateOnly expenseDate, CancellationToken ct)
    {
        var fyStartYear = expenseDate.Month >= 4 ? expenseDate.Year : expenseDate.Year - 1;
        var fyCode = $"{fyStartYear % 100:D2}{(fyStartYear + 1) % 100:D2}";
        var prefix = $"EXP-{fyCode}-";

        var existingNumbers = await _financeDb.ExpenseEntries
            .AsNoTracking()
            .Where(e => e.ExpenseNumber.StartsWith(prefix))
            .Select(e => e.ExpenseNumber)
            .ToListAsync(ct);

        var maxSeq = 0;
        foreach (var number in existingNumbers)
        {
            if (number.Length > prefix.Length && int.TryParse(number[prefix.Length..], out var seq) && seq > maxSeq)
            {
                maxSeq = seq;
            }
        }

        return $"{prefix}{(maxSeq + 1):D4}";
    }

    private static DateOnly GetIstDate(DateTimeOffset utcNow)
    {
        TimeZoneInfo istZone;
        try
        {
            istZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
        }
        catch (TimeZoneNotFoundException)
        {
            istZone = TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
        }

        var istNow = TimeZoneInfo.ConvertTime(utcNow, istZone);
        return DateOnly.FromDateTime(istNow.DateTime);
    }
}
