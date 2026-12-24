using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Tests;

public sealed class StoreExpenseTests
{
    private static readonly DateOnly SampleDate = new(2026, 12, 24);

    private static ExpenseEntry CreateValidDraft(
        GstTreatment gstTreatment = GstTreatment.NoGst,
        decimal gstRate = 0m,
        decimal taxable = 1000m,
        decimal cgst = 0m,
        decimal sgst = 0m,
        decimal igst = 0m,
        decimal total = 1000m) =>
        ExpenseEntry.Create(
            expenseNumber: "EXP-2627-0001",
            expenseDate: SampleDate,
            expenseAccountId: Guid.NewGuid(),
            description: "Monthly electricity bill",
            paidTo: "TSSPDCL",
            paymentMode: ExpensePaymentMode.Upi,
            amountPaid: total,
            gstTreatment: gstTreatment,
            gstRatePercent: gstRate,
            taxableAmount: taxable,
            cgstAmount: cgst,
            sgstAmount: sgst,
            igstAmount: igst,
            totalAmount: total,
            enteredBy: "manager");

    [Fact]
    public void Create_MismatchedGstTotal_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() =>
            CreateValidDraft(
                gstTreatment: GstTreatment.EligibleItc,
                gstRate: 18m,
                taxable: 1000m,
                cgst: 90m,
                sgst: 90m,
                igst: 0m,
                total: 1200m));
    }

    [Theory]
    [InlineData(GstTreatment.NoGst)]
    [InlineData(GstTreatment.Exempt)]
    public void Create_NonZeroGstWhenNoGstOrExempt_ThrowsArgumentException(GstTreatment treatment)
    {
        Assert.Throws<ArgumentException>(() =>
            CreateValidDraft(
                gstTreatment: treatment,
                gstRate: 18m,
                taxable: 1000m,
                cgst: 90m,
                sgst: 90m,
                igst: 0m,
                total: 1180m));
    }

    [Fact]
    public void ApprovalGate_MarkPostedRequiresApprovedAndBlocksDoublePosting()
    {
        var expense = CreateValidDraft();
        var journalId = Guid.NewGuid();

        Assert.Throws<InvalidOperationException>(() => expense.MarkPosted(journalId));

        expense.SubmitForApproval();
        Assert.Equal(ExpenseStatus.PendingApproval, expense.Status);
        Assert.Throws<InvalidOperationException>(() => expense.MarkPosted(journalId));

        expense.Approve("proprietor", TimeProvider.System);
        Assert.Equal(ExpenseStatus.Approved, expense.Status);
        Assert.Equal("proprietor", expense.ApprovedBy);
        Assert.NotNull(expense.ApprovedAt);

        expense.MarkPosted(journalId);
        Assert.Equal(ExpenseStatus.Posted, expense.Status);
        Assert.Equal(journalId, expense.JournalEntryId);

        Assert.Throws<InvalidOperationException>(() => expense.MarkPosted(Guid.NewGuid()));
    }

    [Fact]
    public void RecurringExpenseSchedule_CreatePendingDraft_ProducesDraftWithNoJournalEntry()
    {
        var schedule = RecurringExpenseSchedule.Create(
            title: "Shop Rent",
            expenseAccountId: Guid.NewGuid(),
            frequency: RecurrenceFrequency.Monthly,
            expectedAmount: 25000m,
            nextDueDate: SampleDate);

        var draft = schedule.CreatePendingDraft("EXP-2627-0002", SampleDate, "system");

        Assert.Equal(ExpenseStatus.Draft, draft.Status);
        Assert.Null(draft.JournalEntryId);
        Assert.Equal(schedule.Id, draft.RecurringScheduleId);
        Assert.Equal(25000m, draft.TotalAmount);
        Assert.Equal(ExpensePaymentMode.Unpaid, draft.PaymentMode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    [InlineData(-1)]
    public void ExpenseBudget_InvalidMonth_ThrowsArgumentOutOfRangeException(int invalidMonth)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ExpenseBudget.Create(Guid.NewGuid(), "2026-27", invalidMonth, 10000m));
    }

    [Fact]
    public void ExpenseBudget_NegativeAmount_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ExpenseBudget.Create(Guid.NewGuid(), "2026-27", 12, -1m));
    }
}
