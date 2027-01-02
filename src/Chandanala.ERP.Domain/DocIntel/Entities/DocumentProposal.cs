using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.DocIntel.Enums;

namespace Chandanala.ERP.Domain.DocIntel.Entities;

public sealed class DocumentProposal : AuditableEntity
{
    private DocumentProposal()
    {
    }

    public Guid DocumentId { get; private set; }

    public Guid OcrRunId { get; private set; }

    public DocumentType DocumentType { get; private set; }

    public ProposalStatus Status { get; private set; } = ProposalStatus.DraftProposal;

    public string ProposedPayloadJson { get; private set; } = string.Empty;

    public decimal OverallConfidence { get; private set; }

    public string? ReviewedBy { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? RejectionReason { get; private set; }

    public string? TargetModule { get; private set; }

    public Guid? TargetEntityId { get; private set; }

    public DateTimeOffset? ExecutedAt { get; private set; }

    public static DocumentProposal Create(
        Guid documentId,
        Guid ocrRunId,
        DocumentType documentType,
        string proposedPayloadJson,
        decimal overallConfidence)
    {
        if (documentId == Guid.Empty)
            throw new ArgumentException("DocumentId is required.", nameof(documentId));

        if (ocrRunId == Guid.Empty)
            throw new ArgumentException("OcrRunId is required.", nameof(ocrRunId));

        if (string.IsNullOrWhiteSpace(proposedPayloadJson))
            throw new ArgumentException("ProposedPayloadJson is required.", nameof(proposedPayloadJson));

        if (overallConfidence is < 0m or > 1m)
            throw new ArgumentOutOfRangeException(nameof(overallConfidence), "OverallConfidence must be between 0 and 1.");

        return new DocumentProposal
        {
            DocumentId = documentId,
            OcrRunId = ocrRunId,
            DocumentType = documentType,
            Status = ProposalStatus.DraftProposal,
            ProposedPayloadJson = proposedPayloadJson,
            OverallConfidence = overallConfidence
        };
    }

    public void SubmitForReview()
    {
        if (Status != ProposalStatus.DraftProposal)
            throw new InvalidOperationException("Only DraftProposal proposals can be submitted for review.");

        Status = ProposalStatus.InReview;
    }

    public void Approve(string reviewer, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(reviewer))
            throw new ArgumentException("Reviewer identity is required to approve a proposal.", nameof(reviewer));

        if (Status is not (ProposalStatus.DraftProposal or ProposalStatus.InReview))
            throw new InvalidOperationException($"Cannot approve proposal in {Status} status.");

        Status = ProposalStatus.Approved;
        ReviewedBy = reviewer.Trim();
        ReviewedAt = now;
        RejectionReason = null;
    }

    public void Reject(string reviewer, string reason, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(reviewer))
            throw new ArgumentException("Reviewer identity is required to reject a proposal.", nameof(reviewer));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Rejection reason is required.", nameof(reason));

        if (Status is not (ProposalStatus.DraftProposal or ProposalStatus.InReview))
            throw new InvalidOperationException($"Cannot reject proposal in {Status} status.");

        Status = ProposalStatus.Rejected;
        ReviewedBy = reviewer.Trim();
        ReviewedAt = now;
        RejectionReason = reason.Trim();
    }

    public void MarkExecuted(string targetModule, Guid targetEntityId, DateTimeOffset? executedAt = null)
    {
        if (TargetEntityId is not null || Status == ProposalStatus.Executed)
            throw new InvalidOperationException("Proposal has already been executed.");

        if (Status != ProposalStatus.Approved)
            throw new InvalidOperationException("Proposal must be Approved before execution (No Approval = No Execution).");

        if (string.IsNullOrWhiteSpace(targetModule))
            throw new ArgumentException("TargetModule is required.", nameof(targetModule));

        if (targetEntityId == Guid.Empty)
            throw new ArgumentException("TargetEntityId is required.", nameof(targetEntityId));

        TargetModule = targetModule.Trim();
        TargetEntityId = targetEntityId;
        Status = ProposalStatus.Executed;
        ExecutedAt = executedAt ?? DateTimeOffset.UtcNow;
    }

    public void UpdateProposedPayloadJson(string updatedPayloadJson)
    {
        if (Status == ProposalStatus.Executed)
            throw new InvalidOperationException("Cannot modify payload of an executed proposal.");

        if (string.IsNullOrWhiteSpace(updatedPayloadJson))
            throw new ArgumentException("ProposedPayloadJson is required.", nameof(updatedPayloadJson));

        ProposedPayloadJson = updatedPayloadJson;
    }
}
