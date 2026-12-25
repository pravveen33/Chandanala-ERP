using System.Text.Json;
using Chandanala.ERP.Application.DocIntel.Mappers;
using Chandanala.ERP.Application.DocIntel.Models;
using Chandanala.ERP.Domain.DocIntel.Entities;
using Chandanala.ERP.Domain.DocIntel.Enums;

namespace Chandanala.ERP.Application.Tests.DocIntel;

public sealed class ExpenseProposalMapperTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 25, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public void MapToProposal_PreservesTeluguAndHindiTextParsesIndianFormatsAndBuildsDuplicateKey()
    {
        var mapper = new ExpenseProposalMapper();
        var docId = Guid.NewGuid();
        var run = OcrRun.Create(docId, "Gemini", 1, FixedNow);
        run.Complete(0.95m, null, FixedNow);

        var blocks = new List<OcrTextBlock>
        {
            OcrTextBlock.Create(run.Id, "b1", 1, "విక్రేత: శ్రీ బాలాజీ ట్రేడర్స్\nविक्रेता: श्री बालाजी", 0.96m),
            OcrTextBlock.Create(run.Id, "b2", 1, "GSTIN: 36ABCDE1234F1Z5\nBill No: INV-2026-44\nBill Date: 24/12/2026", 0.97m),
            OcrTextBlock.Create(run.Id, "b3", 1, "Taxable Amount: ₹ 1,000.00\nCGST: ₹ 90.00\nSGST: ₹ 90.00\nTotal Amount: ₹ 1,180.00", 0.95m),
            OcrTextBlock.Create(run.Id, "b4", 1, "Payment Mode: UPI", 0.92m)
        };

        var proposal = mapper.MapToProposal(run, blocks, DocumentType.ExpenseBill);
        var payload = JsonSerializer.Deserialize<ExpenseProposalPayload>(proposal.ProposedPayloadJson, JsonOptions)!;

        Assert.Equal(ProposalStatus.DraftProposal, proposal.Status);
        Assert.Null(proposal.TargetEntityId);
        Assert.Contains("విక్రేత", payload.VendorName.OriginalText);
        Assert.Equal(new DateOnly(2026, 12, 24), payload.BillDate.NormalizedValue);
        Assert.Equal(1180.00m, payload.TotalAmount.NormalizedValue);
        Assert.Equal(FieldValidationStatus.Valid, payload.TotalAmount.ValidationStatus);
        Assert.Equal("36ABCDE1234F1Z5|INV-2026-44|2627", payload.DuplicateKey);
    }

    [Fact]
    public void MapToProposal_FlagsGstArithmeticMismatchAsConflictWithoutRewritingValues()
    {
        var mapper = new ExpenseProposalMapper();
        var run = OcrRun.Create(Guid.NewGuid(), "Gemini", 1, FixedNow);
        run.Complete(0.89m, null, FixedNow);

        var blocks = new List<OcrTextBlock>
        {
            OcrTextBlock.Create(run.Id, "b1", 1, "Taxable Amount: ₹ 1,000.00\nCGST: ₹ 90.00\nSGST: ₹ 90.00\nTotal Amount: ₹ 1,250.00", 0.89m)
        };

        var proposal = mapper.MapToProposal(run, blocks, DocumentType.ExpenseBill);
        var payload = JsonSerializer.Deserialize<ExpenseProposalPayload>(proposal.ProposedPayloadJson, JsonOptions)!;

        Assert.Equal(ProposalStatus.DraftProposal, proposal.Status);
        Assert.Equal(1250.00m, payload.TotalAmount.NormalizedValue);
        Assert.Equal(FieldValidationStatus.Conflict, payload.TotalAmount.ValidationStatus);
    }

    [Fact]
    public void MapToProposal_RoutesWaterBillToExpenseBillNeverCommitment()
    {
        var mapper = new ExpenseProposalMapper();
        var run = OcrRun.Create(Guid.NewGuid(), "Gemini", 1, FixedNow);
        run.Complete(0.91m, null, FixedNow);

        var blocks = new List<OcrTextBlock>
        {
            OcrTextBlock.Create(run.Id, "b1", 1, "GWMC Water Charges\nTotal Amount: ₹ 450.00", 0.91m)
        };

        var proposal = mapper.MapToProposal(run, blocks, DocumentType.CorporationBill);
        var payload = JsonSerializer.Deserialize<ExpenseProposalPayload>(proposal.ProposedPayloadJson, JsonOptions)!;

        Assert.Equal(DocumentType.ExpenseBill, proposal.DocumentType);
        Assert.Equal("6035", payload.SuggestedExpenseAccountCode.NormalizedValue);
        Assert.Equal(ProposalStatus.DraftProposal, proposal.Status);
    }
}
