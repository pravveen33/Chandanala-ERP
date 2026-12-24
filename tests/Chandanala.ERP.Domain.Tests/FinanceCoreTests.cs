using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Tests;

public sealed class FinanceCoreTests
{
    private static readonly DateOnly SampleDate = new(2026, 12, 24);

    private static FinancialPeriod OpenPeriod() =>
        FinancialPeriod.Create("2026-12", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

    [Fact]
    public void Post_UnbalancedEntry_ThrowsInvalidOperationException()
    {
        var period = OpenPeriod();
        var entry = JournalEntry.Create("JV-2026-12-0001", SampleDate, period.Id, "Manual", "Unbalanced test");
        entry.AddLine(Guid.NewGuid(), 100m, 0m);
        entry.AddLine(Guid.NewGuid(), 0m, 90m);

        Assert.Throws<InvalidOperationException>(() =>
            entry.Post(TimeProvider.System, "accountant", period));
        Assert.Equal(JournalEntryStatus.Draft, entry.Status);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-10, 0)]
    [InlineData(0, -10)]
    [InlineData(50, 50)]
    public void AddLine_InvalidDebitCreditAmounts_Throws(decimal debit, decimal credit)
    {
        var period = OpenPeriod();
        var entry = JournalEntry.Create("JV-2026-12-0002", SampleDate, period.Id, "Manual", "Invalid line");

        Assert.ThrowsAny<ArgumentException>(() =>
            entry.AddLine(Guid.NewGuid(), debit, credit));
    }

    [Fact]
    public void PostedEntry_CannotAcceptNewLinesOrBeReposted()
    {
        var period = OpenPeriod();
        var entry = JournalEntry.Create("JV-2026-12-0003", SampleDate, period.Id, "Sales", "Cash sale");
        entry.AddLine(Guid.NewGuid(), 112m, 0m);
        entry.AddLine(Guid.NewGuid(), 0m, 112m);

        entry.Post(TimeProvider.System, "cashier", period);

        Assert.Equal(JournalEntryStatus.Posted, entry.Status);
        Assert.NotNull(entry.PostedAt);
        Assert.Equal("cashier", entry.PostedBy);

        Assert.Throws<InvalidOperationException>(() =>
            entry.AddLine(Guid.NewGuid(), 10m, 0m));

        Assert.Throws<InvalidOperationException>(() =>
            entry.Post(TimeProvider.System, "cashier", period));
    }

    [Fact]
    public void Post_IntoClosedFinancialPeriod_ThrowsInvalidOperationException()
    {
        var period = OpenPeriod();
        period.Close(TimeProvider.System, "admin");

        var entry = JournalEntry.Create("JV-2026-12-0004", SampleDate, period.Id, "Manual", "Closed period test");
        entry.AddLine(Guid.NewGuid(), 250m, 0m);
        entry.AddLine(Guid.NewGuid(), 0m, 250m);

        Assert.Throws<InvalidOperationException>(() =>
            entry.Post(TimeProvider.System, "admin", period));
        Assert.Equal(JournalEntryStatus.Draft, entry.Status);
    }

    [Fact]
    public void CreateReversal_ProducesExactBalancedMirrorAndMarksOriginalReversed()
    {
        var period = OpenPeriod();
        var cashAccount = Guid.NewGuid();
        var salesAccount = Guid.NewGuid();
        var gstAccount = Guid.NewGuid();
        var customerId = Guid.NewGuid();

        var original = JournalEntry.Create("SI-2026-12-0001", SampleDate, period.Id, "Sales", "Invoice #1");
        original.AddLine(cashAccount, 112m, 0m, PartyType.Customer, customerId, "Cash received");
        original.AddLine(salesAccount, 0m, 100m, description: "Taxable sales");
        original.AddLine(gstAccount, 0m, 12m, description: "Output GST");
        original.Post(TimeProvider.System, "cashier", period);

        var reversal = original.CreateReversal(
            "CN-2026-12-0001",
            SampleDate,
            period.Id,
            "Reversal of Invoice #1",
            TimeProvider.System,
            "supervisor",
            period.IsClosed);

        Assert.Equal(JournalEntryStatus.Reversed, original.Status);
        Assert.Equal(JournalEntryStatus.Posted, reversal.Status);
        Assert.Equal(original.Id, reversal.ReversedEntryId);
        Assert.Equal(3, reversal.Lines.Count);
        Assert.Equal(reversal.Lines.Sum(l => l.DebitAmount), reversal.Lines.Sum(l => l.CreditAmount));
        Assert.Equal(112m, reversal.Lines.Sum(l => l.DebitAmount));

        var cashReversal = Assert.Single(reversal.Lines, l => l.AccountId == cashAccount);
        Assert.Equal(0m, cashReversal.DebitAmount);
        Assert.Equal(112m, cashReversal.CreditAmount);
        Assert.Equal(PartyType.Customer, cashReversal.PartyType);
        Assert.Equal(customerId, cashReversal.PartyId);
    }

    [Fact]
    public void VoucherSequence_AllocateNext_FormatsAndIncrements()
    {
        var sequence = VoucherSequence.Create(VoucherType.JV, "JV", "2026-12");

        Assert.Equal("JV-2026-12-0001", sequence.AllocateNext());
        Assert.Equal("JV-2026-12-0002", sequence.AllocateNext());
        Assert.Equal(3, sequence.NextNumber);
    }
}
