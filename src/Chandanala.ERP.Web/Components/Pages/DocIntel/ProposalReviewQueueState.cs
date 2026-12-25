using System.Globalization;
using System.Text.Json;
using Chandanala.ERP.Application.DocIntel;
using Chandanala.ERP.Application.DocIntel.Models;
using Chandanala.ERP.Application.DocIntel.Services;
using Chandanala.ERP.Domain.DocIntel.Entities;
using Chandanala.ERP.Domain.DocIntel.Enums;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Web.Components.Pages.DocIntel;

public enum ProposalQueueTab
{
    Draft = 0,
    Approved = 1,
    Rejected = 2,
    All = 3
}

public enum ProposalCategory
{
    Expense = 0,
    Commitment = 1
}

public sealed record ProposalConflictFlag(
    string Category,
    string FieldName,
    FieldValidationStatus Status,
    string Message);

public sealed record ProposalSummary(
    ProposalCategory Category,
    string Counterparty,
    string ReferenceNumber,
    string DateDisplay,
    string AmountDisplay,
    string DetailsDisplay,
    IReadOnlyList<ProposalConflictFlag> ConflictFlags);

public sealed record ProposalQueueItem(
    DocumentProposal Proposal,
    string DocumentCode,
    string OriginalFileName,
    string Sha256Hash,
    string Sha256Prefix,
    ProposalSummary Summary);

public sealed class ProposalReviewQueueState
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly CultureInfo InrCulture = CultureInfo.GetCultureInfo("en-IN");

    public ProposalQueueTab ActiveTab { get; private set; } = ProposalQueueTab.Draft;

    public IReadOnlyList<ProposalQueueItem> AllItems { get; private set; } = [];

    public IReadOnlyList<ProposalQueueItem> FilteredItems => ActiveTab switch
    {
        ProposalQueueTab.Draft => AllItems
            .Where(x => x.Proposal.Status is ProposalStatus.DraftProposal or ProposalStatus.InReview)
            .ToList(),
        ProposalQueueTab.Approved => AllItems
            .Where(x => x.Proposal.Status == ProposalStatus.Approved)
            .ToList(),
        ProposalQueueTab.Rejected => AllItems
            .Where(x => x.Proposal.Status == ProposalStatus.Rejected)
            .ToList(),
        _ => AllItems
    };

    public int DraftCount { get; private set; }
    public int ApprovedCount { get; private set; }
    public int RejectedCount { get; private set; }
    public int ConflictCount { get; private set; }

    public async Task LoadAsync(IDocIntelDbContext docIntelDb, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(docIntelDb);

        var proposals = await docIntelDb.DocumentProposals
            .AsNoTracking()
            .OrderByDescending(p => p.CreatedUtc)
            .ToListAsync(ct);

        var documentIds = proposals.Select(p => p.DocumentId).Distinct().ToList();
        var documents = documentIds.Count > 0
            ? await docIntelDb.Documents
                .AsNoTracking()
                .Where(d => documentIds.Contains(d.Id))
                .ToDictionaryAsync(d => d.Id, ct)
            : new Dictionary<Guid, DocIntelDocument>();

        var items = proposals.Select(p =>
        {
            documents.TryGetValue(p.DocumentId, out var doc);
            var docCode = doc?.DocumentCode ?? p.DocumentId.ToString("N")[..8];
            var fileName = doc?.OriginalFileName ?? "Unknown Document";
            var sha256 = doc?.Sha256Hash ?? string.Empty;
            var shaPrefix = sha256.Length >= 12 ? sha256[..12] : sha256;
            var summary = ParseProposalSummary(p);

            return new ProposalQueueItem(p, docCode, fileName, sha256, shaPrefix, summary);
        }).ToList();

        AllItems = items;
        DraftCount = items.Count(x => x.Proposal.Status is ProposalStatus.DraftProposal or ProposalStatus.InReview);
        ApprovedCount = items.Count(x => x.Proposal.Status == ProposalStatus.Approved);
        RejectedCount = items.Count(x => x.Proposal.Status == ProposalStatus.Rejected);
        ConflictCount = items.Count(x => x.Summary.ConflictFlags.Count > 0);
    }

    public void SelectTab(ProposalQueueTab tab) => ActiveTab = tab;

    public int GetTabCount(ProposalQueueTab tab) => tab switch
    {
        ProposalQueueTab.Draft => DraftCount,
        ProposalQueueTab.Approved => ApprovedCount,
        ProposalQueueTab.Rejected => RejectedCount,
        _ => AllItems.Count
    };

    public async Task<DocumentProposal> ApproveAsync(
        IDocIntelDbContext docIntelDb,
        Guid proposalId,
        string reviewerName,
        TimeProvider timeProvider,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(docIntelDb);
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (string.IsNullOrWhiteSpace(reviewerName))
            throw new ArgumentException("Reviewer Name is required before approving a proposal.", nameof(reviewerName));

        var proposal = await docIntelDb.DocumentProposals
            .FirstOrDefaultAsync(p => p.Id == proposalId, ct)
            ?? throw new InvalidOperationException("Proposal was not found.");

        proposal.Approve(reviewerName, timeProvider.GetUtcNow());
        await docIntelDb.SaveChangesAsync(ct);
        return proposal;
    }

    public async Task<DocumentProposal> RejectAsync(
        IDocIntelDbContext docIntelDb,
        Guid proposalId,
        string reviewerName,
        string rejectionReason,
        TimeProvider timeProvider,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(docIntelDb);
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (string.IsNullOrWhiteSpace(reviewerName))
            throw new ArgumentException("Reviewer Name is required before rejecting a proposal.", nameof(reviewerName));

        if (string.IsNullOrWhiteSpace(rejectionReason))
            throw new ArgumentException("Reviewer Note / Rejection Reason is required when rejecting a proposal.", nameof(rejectionReason));

        var proposal = await docIntelDb.DocumentProposals
            .FirstOrDefaultAsync(p => p.Id == proposalId, ct)
            ?? throw new InvalidOperationException("Proposal was not found.");

        proposal.Reject(reviewerName, rejectionReason, timeProvider.GetUtcNow());
        await docIntelDb.SaveChangesAsync(ct);
        return proposal;
    }

    public static bool CanSendToExpenseQueue(ProposalQueueItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return item.Proposal.Status == ProposalStatus.Approved
            && item.Proposal.TargetEntityId is null
            && item.Summary.Category == ProposalCategory.Expense;
    }

    public async Task<ExpenseProposalHandoffResult> HandOffExpenseAsync(
        IDocumentProposalHandoffService handoffService,
        Guid proposalId,
        string operatorName,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(handoffService);

        if (string.IsNullOrWhiteSpace(operatorName))
            throw new ArgumentException("Reviewer / Operator Name is required before sending to Expense Queue.", nameof(operatorName));

        return await handoffService.HandOffExpenseProposalAsync(proposalId, operatorName, ct);
    }

    public static ProposalCategory ResolveCategory(DocumentType documentType) => documentType switch
    {
        DocumentType.ChitReceipt or DocumentType.SagamReceipt or DocumentType.CorporationBill or DocumentType.ElectricityBill
            => ProposalCategory.Commitment,
        _ => ProposalCategory.Expense
    };

    public static ProposalSummary ParseProposalSummary(DocumentProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);

        var category = ResolveCategory(proposal.DocumentType);
        if (category == ProposalCategory.Commitment)
        {
            var payload = TryDeserialize<CommitmentProposalPayload>(proposal.ProposedPayloadJson);
            if (payload is not null)
            {
                return BuildCommitmentSummary(payload);
            }
        }
        else
        {
            var payload = TryDeserialize<ExpenseProposalPayload>(proposal.ProposedPayloadJson);
            if (payload is not null)
            {
                return BuildExpenseSummary(payload);
            }
        }

        return new ProposalSummary(
            Category: category,
            Counterparty: "Unparsed Payload",
            ReferenceNumber: "-",
            DateDisplay: "-",
            AmountDisplay: "-",
            DetailsDisplay: "Unable to parse extracted JSON payload.",
            ConflictFlags:
            [
                new ProposalConflictFlag("Payload", "ProposedPayloadJson", FieldValidationStatus.Invalid, "Payload JSON could not be parsed.")
            ]);
    }

    private static ProposalSummary BuildExpenseSummary(ExpenseProposalPayload payload)
    {
        var flags = new List<ProposalConflictFlag>();

        CheckFieldFlag(flags, "GST", "SupplierGstin", payload.SupplierGstin);
        CheckFieldFlag(flags, "GST", "GstTreatmentCandidate", payload.GstTreatmentCandidate);
        CheckFieldFlag(flags, "GST", "GstRatePercent", payload.GstRatePercent);
        CheckFieldFlag(flags, "GST", "CgstAmount", payload.CgstAmount);
        CheckFieldFlag(flags, "GST", "SgstAmount", payload.SgstAmount);
        CheckFieldFlag(flags, "GST", "IgstAmount", payload.IgstAmount);
        CheckFieldFlag(flags, "Date", "BillDate", payload.BillDate);
        CheckFieldFlag(flags, "Amount", "TaxableAmount", payload.TaxableAmount);
        CheckFieldFlag(flags, "Amount", "TotalAmount", payload.TotalAmount);

        var gstTotal = (payload.CgstAmount?.NormalizedValue ?? 0m)
            + (payload.SgstAmount?.NormalizedValue ?? 0m)
            + (payload.IgstAmount?.NormalizedValue ?? 0m);

        var counterparty = payload.VendorName?.NormalizedValue ?? payload.VendorName?.OriginalText ?? "Unknown Vendor";
        var refNo = payload.BillNumber?.NormalizedValue ?? payload.BillNumber?.OriginalText ?? "-";
        var dateDisplay = payload.BillDate?.NormalizedValue?.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)
            ?? payload.BillDate?.OriginalText
            ?? "-";
        var amountDisplay = payload.TotalAmount?.NormalizedValue.HasValue == true
            ? FormatInr(payload.TotalAmount.NormalizedValue.Value)
            : "-";

        var accountCode = payload.SuggestedExpenseAccountCode?.NormalizedValue ?? "-";
        var gstTreatment = payload.GstTreatmentCandidate?.NormalizedValue?.ToString() ?? "-";
        var gstin = payload.SupplierGstin?.NormalizedValue ?? "No GSTIN";
        var taxable = payload.TaxableAmount?.NormalizedValue.HasValue == true
            ? FormatInr(payload.TaxableAmount.NormalizedValue.Value)
            : "-";

        var details = $"Acct: {accountCode} · GSTIN: {gstin} · {gstTreatment} (Taxable {taxable}, GST {FormatInr(gstTotal)})";

        return new ProposalSummary(
            ProposalCategory.Expense,
            counterparty,
            refNo,
            dateDisplay,
            amountDisplay,
            details,
            flags);
    }

    private static ProposalSummary BuildCommitmentSummary(CommitmentProposalPayload payload)
    {
        var flags = new List<ProposalConflictFlag>();

        CheckFieldFlag(flags, "Date", "PaymentDate", payload.PaymentDate);
        CheckFieldFlag(flags, "Amount", "AmountDue", payload.AmountDue);
        CheckFieldFlag(flags, "Amount", "AmountPaid", payload.AmountPaid);
        CheckFieldFlag(flags, "Scope", "CommitmentTypeCandidate", payload.CommitmentTypeCandidate);

        if (payload.AmountDue?.NormalizedValue.HasValue == true
            && payload.AmountPaid?.NormalizedValue.HasValue == true
            && payload.AmountPaid.NormalizedValue.Value != payload.AmountDue.NormalizedValue.Value)
        {
            flags.Add(new ProposalConflictFlag(
                "Amount",
                "AmountPaid",
                FieldValidationStatus.Conflict,
                $"Paid ({FormatInr(payload.AmountPaid.NormalizedValue.Value)}) differs from Due ({FormatInr(payload.AmountDue.NormalizedValue.Value)})."));
        }

        if (payload.RequiresManualScopeCheck)
        {
            flags.Add(new ProposalConflictFlag(
                "Scope",
                "OwnershipScopeCandidate",
                FieldValidationStatus.Warning,
                "Manual ownership scope check required."));
        }

        var counterparty = payload.OrganisationName?.NormalizedValue ?? payload.OrganisationName?.OriginalText ?? "Unknown Organisation";
        var refNo = payload.ReceiptNumber?.NormalizedValue ?? payload.ReceiptNumber?.OriginalText ?? "-";
        var dateDisplay = payload.PaymentDate?.NormalizedValue?.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)
            ?? payload.PaymentDate?.OriginalText
            ?? "-";
        var amountDisplay = payload.AmountPaid?.NormalizedValue.HasValue == true
            ? FormatInr(payload.AmountPaid.NormalizedValue.Value)
            : (payload.AmountDue?.NormalizedValue.HasValue == true ? FormatInr(payload.AmountDue.NormalizedValue.Value) : "-");

        var commitType = payload.CommitmentTypeCandidate?.NormalizedValue?.ToString() ?? "Unknown";
        var member = payload.AccountOrMemberNumber?.NormalizedValue ?? "-";
        var period = payload.PaymentPeriod?.NormalizedValue ?? "-";
        var details = $"Type: {commitType} · Member/Acct: {member} · Period: {period}";

        return new ProposalSummary(
            ProposalCategory.Commitment,
            counterparty,
            refNo,
            dateDisplay,
            amountDisplay,
            details,
            flags);
    }

    private static void CheckFieldFlag<T>(
        List<ProposalConflictFlag> flags,
        string category,
        string fieldName,
        ExtractedField<T>? field)
    {
        if (field is null)
            return;

        if (field.ValidationStatus is FieldValidationStatus.Conflict or FieldValidationStatus.Invalid or FieldValidationStatus.Warning or FieldValidationStatus.Unreadable)
        {
            var detail = string.IsNullOrWhiteSpace(field.OriginalText)
                ? $"{fieldName}: {field.ValidationStatus}"
                : $"{fieldName}: {field.ValidationStatus} ('{field.OriginalText}')";

            flags.Add(new ProposalConflictFlag(category, fieldName, field.ValidationStatus, detail));
        }
    }

    private static T? TryDeserialize<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static string FormatInr(decimal amount) =>
        string.Format(InrCulture, "₹ {0:#,##0.00}", amount);
}
