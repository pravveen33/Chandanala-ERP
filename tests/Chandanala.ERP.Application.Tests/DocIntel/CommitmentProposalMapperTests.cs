using System.Text.Json;
using Chandanala.ERP.Application.DocIntel.Mappers;
using Chandanala.ERP.Application.DocIntel.Models;
using Chandanala.ERP.Domain.DocIntel.Entities;
using Chandanala.ERP.Domain.DocIntel.Enums;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Application.Tests.DocIntel;

public sealed class CommitmentProposalMapperTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 25, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public void MapToProposal_PreservesOriginalTextSetsManualScopeCheckAndEmitsDraftProposal()
    {
        var mapper = new CommitmentProposalMapper();
        var run = OcrRun.Create(Guid.NewGuid(), "Gemini", 1, FixedNow);
        run.Complete(0.93m, null, FixedNow);

        var blocks = new List<OcrTextBlock>
        {
            OcrTextBlock.Create(run.Id, "b1", 1, "సంగం: హన్మకొండ చిట్ ఫండ్\nReceipt No: CH-881\nPayment Date: 24/12/2026", 0.94m),
            OcrTextBlock.Create(run.Id, "b2", 1, "Amount Paid: ₹ 5,000.00\nTransaction Ref: UTR998877", 0.92m)
        };

        var proposal = mapper.MapToProposal(run, blocks, DocumentType.ChitReceipt);
        var payload = JsonSerializer.Deserialize<CommitmentProposalPayload>(proposal.ProposedPayloadJson, JsonOptions)!;

        Assert.Equal(ProposalStatus.DraftProposal, proposal.Status);
        Assert.Null(proposal.TargetEntityId);
        Assert.True(payload.RequiresManualScopeCheck);
        Assert.Contains("సంగం", payload.OrganisationName.OriginalText);
        Assert.Equal(CommitmentType.Chit, payload.CommitmentTypeCandidate.NormalizedValue);
        Assert.Equal(5000.00m, payload.AmountPaid.NormalizedValue);
        Assert.Equal(new DateOnly(2026, 12, 24), payload.PaymentDate.NormalizedValue);
    }

    [Fact]
    public void MapToProposal_NeverClassifiesWaterOrPropertyTaxAsCommitmentType()
    {
        var mapper = new CommitmentProposalMapper();
        var run = OcrRun.Create(Guid.NewGuid(), "Gemini", 1, FixedNow);
        run.Complete(0.90m, null, FixedNow);

        var blocks = new List<OcrTextBlock>
        {
            OcrTextBlock.Create(run.Id, "b1", 1, "Property Tax & Water Bill Assessment\nAmount Paid: ₹ 1,200.00", 0.90m)
        };

        var proposal = mapper.MapToProposal(run, blocks, DocumentType.Other);
        var payload = JsonSerializer.Deserialize<CommitmentProposalPayload>(proposal.ProposedPayloadJson, JsonOptions)!;

        Assert.Equal(ProposalStatus.DraftProposal, proposal.Status);
        Assert.True(payload.RequiresManualScopeCheck);
        Assert.Null(payload.CommitmentTypeCandidate.NormalizedValue);
        Assert.Equal(FieldValidationStatus.Invalid, payload.CommitmentTypeCandidate.ValidationStatus);
    }
}
