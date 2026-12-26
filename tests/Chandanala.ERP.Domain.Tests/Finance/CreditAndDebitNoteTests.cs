using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Tests.Finance;

public sealed class CreditAndDebitNoteTests
{
    private static readonly DateOnly Today = new(2026, 12, 26);
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CreditNote_Create_RejectsBothPartyIdsEmptyOrBothSet()
    {
        Assert.Throws<ArgumentException>(() => CreditNote.Create(
            "CN-001", CreditNoteType.SalesReturn, NoteDocumentCategory.GstStatutory, Today, 500m, "Return",
            customerId: null, supplierId: null));

        Assert.Throws<ArgumentException>(() => CreditNote.Create(
            "CN-002", CreditNoteType.SalesReturn, NoteDocumentCategory.GstStatutory, Today, 500m, "Return",
            customerId: Guid.NewGuid(), supplierId: Guid.NewGuid()));
    }

    [Fact]
    public void DebitNote_Create_RequiresSupplierId_AndDefaultsLinkedStockAdjustmentIdToNull()
    {
        Assert.Throws<ArgumentException>(() => DebitNote.Create(
            "DN-001", Guid.Empty, NoteDocumentCategory.GstStatutory, Today, 800m, "Expired return"));

        var dn = DebitNote.Create(
            "DN-002", Guid.NewGuid(), NoteDocumentCategory.InternalCommercial, Today, 800m, "Short supply claim");

        Assert.Equal(NoteWorkflowStatus.Draft, dn.Status);
        Assert.Null(dn.LinkedStockAdjustmentId);
        Assert.Equal(0m, dn.SettledAmount);
    }

    [Fact]
    public void WorkflowTransitionGuards_RejectSkippingApproval_AndRejectCancelAfterSettlement()
    {
        var cn = CreditNote.Create(
            "CN-003", CreditNoteType.SalesReturn, NoteDocumentCategory.GstStatutory, Today, 1000m, "Return",
            customerId: Guid.NewGuid());
        cn.AddItem(Guid.NewGuid(), Guid.NewGuid(), "B1", 2m, 450m, 100m, 1000m);

        // Cannot approve directly from Draft
        Assert.Throws<InvalidOperationException>(() => cn.Approve("Owner", Now));

        // Cannot settle directly from Draft
        Assert.Throws<InvalidOperationException>(() => cn.RecordSettlement(200m));

        cn.SubmitForApproval();
        // Cannot edit items once submitted
        Assert.Throws<InvalidOperationException>(() =>
            cn.AddItem(Guid.NewGuid(), null, null, 1m, 100m, 0m, 100m));

        cn.Approve("Owner", Now);
        cn.MarkPendingCollection();
        cn.RecordSettlement(400m);

        Assert.Equal(NoteWorkflowStatus.PartiallyCollected, cn.Status);
        Assert.Throws<InvalidOperationException>(() => cn.Cancel("Too late"));

        cn.RecordSettlement(600m);
        Assert.Equal(NoteWorkflowStatus.Completed, cn.Status);
    }
}
