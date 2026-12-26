using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Domain.Procurement.Entities;

namespace Chandanala.ERP.Domain.Tests.Operations;

public sealed class ReturnsAndAdjustmentsTests
{
    private static readonly DateOnly Today = new(2026, 12, 26);
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void StockAdjustment_Create_RejectsZeroOrNegativeQuantity(decimal qty)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => StockAdjustment.Create(
            "ADJ-001", Guid.NewGuid(), Guid.NewGuid(), "B1", Today,
            StockAdjustmentReason.Expiry, StockAdjustmentDirection.Out, qty));
    }

    [Fact]
    public void StockAdjustment_BlocksEditsAfterApproval_AndRequiresApprovalBeforeLinkingStockTransaction()
    {
        var adj = StockAdjustment.Create(
            "ADJ-002", Guid.NewGuid(), Guid.NewGuid(), "B2", Today,
            StockAdjustmentReason.Breakage, StockAdjustmentDirection.Out, 3m, "Broken strip");

        Assert.Throws<InvalidOperationException>(() => adj.LinkStockTransaction(Guid.NewGuid()));
        Assert.Throws<InvalidOperationException>(() => adj.Approve("Manager", Now));

        adj.SubmitForApproval();
        adj.Approve("Inventory Manager", Now);

        Assert.Throws<InvalidOperationException>(() => adj.UpdateDetails(5m, "Tamper"));
        Assert.Throws<InvalidOperationException>(() => adj.Cancel());

        var txId = Guid.NewGuid();
        adj.LinkStockTransaction(txId);
        Assert.Equal(txId, adj.LinkedStockTransactionId);
    }

    [Fact]
    public void SalesReturn_And_PurchaseReturn_EnforceWorkflowGuards_AndKeepLinkedCreditNoteIdOptional()
    {
        var sr = SalesReturn.Create(
            "SR-001", Guid.NewGuid(), "INV-100", Today, 250m, "Damaged pack");
        Assert.Null(sr.LinkedCreditNoteId);
        Assert.Equal(ReturnWorkflowStatus.Draft, sr.Status);

        sr.AddItem(Guid.NewGuid(), Guid.NewGuid(), "B1", 1m, 223.21m, 26.79m, 250m);
        Assert.Throws<InvalidOperationException>(() => sr.Approve("Owner", Now));
        Assert.Throws<InvalidOperationException>(() => sr.LinkCreditNote(Guid.NewGuid()));

        sr.SubmitForApproval();
        Assert.Throws<InvalidOperationException>(() =>
            sr.AddItem(Guid.NewGuid(), Guid.NewGuid(), "B2", 1m, 100m, 0m, 100m));

        sr.Approve("Owner", Now);
        sr.Complete();
        Assert.Null(sr.LinkedCreditNoteId);
        Assert.Throws<InvalidOperationException>(() => sr.Cancel());

        var pr = PurchaseReturn.Create(
            "PR-001", Guid.NewGuid(), "SUP-INV-9", Guid.NewGuid(), Today, 1200m, "Expired batch");
        Assert.Null(pr.LinkedCreditNoteId);
        pr.AddItem(Guid.NewGuid(), Guid.NewGuid(), "B9", 10m, 107.14m, 128.57m, 1200m);
        pr.SubmitForApproval();
        pr.Approve("Purchase Manager", Now);

        var cnId = Guid.NewGuid();
        pr.LinkCreditNote(cnId);
        Assert.Equal(cnId, pr.LinkedCreditNoteId);
        pr.Complete();
        Assert.Equal(ReturnWorkflowStatus.Completed, pr.Status);
    }
}
