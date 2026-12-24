using Chandanala.ERP.Domain.DocIntel.Entities;
using Chandanala.ERP.Domain.DocIntel.Enums;

namespace Chandanala.ERP.Domain.Tests.DocIntel;

public sealed class DocumentProposalTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void MarkExecuted_RejectsDraftProposal()
    {
        var proposal = CreateProposal();

        var ex = Assert.Throws<InvalidOperationException>(
            () => proposal.MarkExecuted("StoreExpenses", Guid.NewGuid(), FixedNow));

        Assert.Contains("Approved", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(proposal.TargetEntityId);
        Assert.Equal(ProposalStatus.DraftProposal, proposal.Status);
    }

    [Fact]
    public void MarkExecuted_RejectsRejectedProposal()
    {
        var proposal = CreateProposal();
        proposal.SubmitForReview();
        proposal.Reject("Owner", "Blur image", FixedNow);

        var ex = Assert.Throws<InvalidOperationException>(
            () => proposal.MarkExecuted("StoreExpenses", Guid.NewGuid(), FixedNow));

        Assert.Contains("Approved", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(proposal.TargetEntityId);
        Assert.Equal(ProposalStatus.Rejected, proposal.Status);
    }

    [Fact]
    public void MarkExecuted_RejectsDoubleExecutionWhenTargetEntityIdAlreadySet()
    {
        var proposal = CreateProposal();
        proposal.SubmitForReview();
        proposal.Approve("Owner", FixedNow);

        var firstTargetId = Guid.NewGuid();
        proposal.MarkExecuted("StoreExpenses", firstTargetId, FixedNow);

        var ex = Assert.Throws<InvalidOperationException>(
            () => proposal.MarkExecuted("StoreExpenses", Guid.NewGuid(), FixedNow));

        Assert.Contains("already", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(firstTargetId, proposal.TargetEntityId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Approve_RequiresNonEmptyReviewerIdentity(string reviewer)
    {
        var proposal = CreateProposal();
        proposal.SubmitForReview();

        Assert.Throws<ArgumentException>(() => proposal.Approve(reviewer, FixedNow));
        Assert.Equal(ProposalStatus.InReview, proposal.Status);
        Assert.Null(proposal.ReviewedBy);
    }

    private static DocumentProposal CreateProposal() =>
        DocumentProposal.Create(
            documentId: Guid.NewGuid(),
            ocrRunId: Guid.NewGuid(),
            documentType: DocumentType.ExpenseBill,
            proposedPayloadJson: "{\"totalAmount\": 500}",
            overallConfidence: 0.94m);
}
