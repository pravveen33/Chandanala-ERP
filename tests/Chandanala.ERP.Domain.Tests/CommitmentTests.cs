using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Tests;

public sealed class CommitmentTests
{
    private static readonly DateOnly StartDate = new(2026, 12, 1);

    [Fact]
    public void FinancialCommitment_InvalidDateRangeOrNegativeAmounts_Throws()
    {
        var accountId = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() =>
            FinancialCommitment.Create(
                "CHIT-0001",
                CommitmentType.Chit,
                OwnershipScope.Business,
                "Shriram Chit",
                100000m,
                5000m,
                StartDate,
                accountId,
                endDate: StartDate.AddDays(-1)));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FinancialCommitment.Create(
                "CHIT-0001",
                CommitmentType.Chit,
                OwnershipScope.Business,
                "Shriram Chit",
                -1m,
                5000m,
                StartDate,
                accountId));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FinancialCommitment.Create(
                "CHIT-0001",
                CommitmentType.Chit,
                OwnershipScope.Business,
                "Shriram Chit",
                100000m,
                -10m,
                StartDate,
                accountId));
    }

    [Fact]
    public void CommitmentInstalment_PendingAmountOverpaymentAndStatusTransitions()
    {
        var dueDate = new DateOnly(2026, 12, 10);
        var instalment = CommitmentInstalment.Create(Guid.NewGuid(), "2026-12", dueDate, 5000m);

        Assert.Equal(5000m, instalment.PendingAmount);
        Assert.Equal(InstalmentStatus.Pending, instalment.Status);

        instalment.RefreshStatus(dueDate.AddDays(1));
        Assert.Equal(InstalmentStatus.Overdue, instalment.Status);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            instalment.RecordPayment(0m, dueDate, true));
        Assert.Throws<InvalidOperationException>(() =>
            instalment.RecordPayment(5001m, dueDate, true));

        instalment.RecordPayment(2000m, dueDate, hasEvidenceOrApproval: false);
        Assert.Equal(3000m, instalment.PendingAmount);
        Assert.Equal(InstalmentStatus.PartPaid, instalment.Status);

        // No Evidence = No Completion
        Assert.Throws<InvalidOperationException>(() =>
            instalment.RecordPayment(3000m, dueDate, hasEvidenceOrApproval: false));

        instalment.RecordPayment(3000m, dueDate, hasEvidenceOrApproval: true);
        Assert.Equal(0m, instalment.PendingAmount);
        Assert.Equal(InstalmentStatus.Paid, instalment.Status);
    }

    [Fact]
    public void CommitmentPayment_Confirm_EnforcesEvidenceAndPreventsDoubleConfirmation()
    {
        var paymentWithoutEvidence = CommitmentPayment.Create(
            Guid.NewGuid(),
            StartDate,
            5000m,
            CommitmentPaymentMode.Cash);

        Assert.Throws<InvalidOperationException>(() =>
            paymentWithoutEvidence.Confirm("manager", TimeProvider.System));

        var payment = CommitmentPayment.Create(
            Guid.NewGuid(),
            StartDate,
            5000m,
            CommitmentPaymentMode.Upi,
            transactionRef: "UTR123456789");

        var journalId = Guid.NewGuid();
        payment.Confirm("manager", TimeProvider.System, journalId);

        Assert.Equal("manager", payment.ConfirmedBy);
        Assert.NotNull(payment.ConfirmedAt);
        Assert.Equal(journalId, payment.JournalEntryId);

        Assert.Throws<InvalidOperationException>(() =>
            payment.Confirm("manager", TimeProvider.System));
    }
}
