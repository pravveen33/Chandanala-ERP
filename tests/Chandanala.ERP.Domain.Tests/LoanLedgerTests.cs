using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Chandanala.ERP.Domain.Finance.Services;

namespace Chandanala.ERP.Domain.Tests;

public sealed class LoanLedgerTests
{
    private static readonly DateOnly StartDate = new(2026, 1, 1);

    [Theory]
    [InlineData(LoanType.BusinessLoan, OwnershipScope.Business)]
    [InlineData(LoanType.Overdraft, OwnershipScope.Business)]
    [InlineData(LoanType.EquipmentLoan, OwnershipScope.Business)]
    [InlineData(LoanType.PersonalLoan, OwnershipScope.Personal)]
    [InlineData(LoanType.BikeLoan, OwnershipScope.Personal)]
    [InlineData(LoanType.CarLoan, OwnershipScope.Personal)]
    [InlineData(LoanType.HousingLoan, OwnershipScope.Personal)]
    public void DefaultScopeFor_MapsBusinessAndPersonalLoansCorrectly(
        LoanType loanType,
        OwnershipScope expectedScope)
    {
        Assert.Equal(expectedScope, LoanLedgerCalculator.DefaultScopeFor(loanType));
    }

    [Fact]
    public void MaskReferenceNumber_MasksAllButLastFourCharacters()
    {
        Assert.Equal("-", LoanLedgerCalculator.MaskReferenceNumber(null));
        Assert.Equal("-", LoanLedgerCalculator.MaskReferenceNumber("   "));
        Assert.Equal("••••", LoanLedgerCalculator.MaskReferenceNumber("1234"));
        Assert.Equal("••••••7890", LoanLedgerCalculator.MaskReferenceNumber("1234567890"));
    }

    [Fact]
    public void GetBusinessPnLEligibleLoans_ExcludesAllPersonalLoanCategories()
    {
        var accountId = Guid.NewGuid();
        var businessLoan = CreateLoan("LOAN-BUS-1", LoanType.BusinessLoan, OwnershipScope.Business, 500000m, 400000m, 15000m, accountId);
        var personalLoan = CreateLoan("LOAN-PER-1", LoanType.PersonalLoan, OwnershipScope.Personal, 200000m, 150000m, 7000m, accountId);
        var bikeLoan = CreateLoan("LOAN-BIK-1", LoanType.BikeLoan, OwnershipScope.Personal, 100000m, 60000m, 3500m, accountId);
        var carLoan = CreateLoan("LOAN-CAR-1", LoanType.CarLoan, OwnershipScope.Personal, 800000m, 650000m, 18000m, accountId);
        var housingLoan = CreateLoan("LOAN-HOU-1", LoanType.HousingLoan, OwnershipScope.Personal, 3500000m, 3000000m, 32000m, accountId);

        var eligible = LoanLedgerCalculator.GetBusinessPnLEligibleLoans([businessLoan, personalLoan, bikeLoan, carLoan, housingLoan]);

        Assert.Single(eligible);
        Assert.Equal("LOAN-BUS-1", eligible[0].CommitmentCode);
    }

    [Fact]
    public void CalculateRollup_SeparatesBusinessAndPersonalTotalsAndRespectsStatus()
    {
        var accountId = Guid.NewGuid();
        var businessActive = CreateLoan("LOAN-B1", LoanType.BusinessLoan, OwnershipScope.Business, 500000m, 350000m, 12000m, accountId);
        var businessPaused = CreateLoan("LOAN-B2", LoanType.Overdraft, OwnershipScope.Business, 200000m, 100000m, 5000m, accountId);
        businessPaused.UpdateLoan(
            LoanType.Overdraft,
            OwnershipScope.Business,
            "SBI OD",
            "OD-99887766",
            200000m,
            10.5m,
            24,
            5000m,
            5,
            100000m,
            StartDate,
            StartDate.AddMonths(24),
            CommitmentStatus.Paused);

        var personalActive = CreateLoan("LOAN-P1", LoanType.CarLoan, OwnershipScope.Personal, 800000m, 500000m, 18000m, accountId);
        var personalClosed = CreateLoan("LOAN-P2", LoanType.BikeLoan, OwnershipScope.Personal, 90000m, 0m, 3000m, accountId);
        personalClosed.UpdateLoan(
            LoanType.BikeLoan,
            OwnershipScope.Personal,
            "HDFC Bike",
            "BIKE-11223344",
            90000m,
            11.0m,
            24,
            3000m,
            10,
            0m,
            StartDate,
            StartDate.AddMonths(24),
            CommitmentStatus.Closed);

        var nonLoan = FinancialCommitment.Create(
            "CHIT-001",
            CommitmentType.Chit,
            OwnershipScope.Business,
            "Chit Fund",
            100000m,
            5000m,
            StartDate,
            accountId);

        var rollup = LoanLedgerCalculator.CalculateRollup([businessActive, businessPaused, personalActive, personalClosed, nonLoan]);

        Assert.Equal(1, rollup.Business.ActiveCount);
        Assert.Equal(450000m, rollup.Business.TotalOutstanding);
        Assert.Equal(12000m, rollup.Business.MonthlyEmiTotal);

        Assert.Equal(1, rollup.Personal.ActiveCount);
        Assert.Equal(500000m, rollup.Personal.TotalOutstanding);
        Assert.Equal(18000m, rollup.Personal.MonthlyEmiTotal);
    }

    private static FinancialCommitment CreateLoan(
        string code,
        LoanType loanType,
        OwnershipScope scope,
        decimal principal,
        decimal outstanding,
        decimal emi,
        Guid accountId)
    {
        var entity = FinancialCommitment.Create(
            code,
            CommitmentType.Loan,
            scope,
            $"Lender {code}",
            principal,
            emi,
            StartDate,
            accountId,
            referenceNumber: "ACCT12345678",
            totalInstalments: 36,
            maturityDate: StartDate.AddMonths(36));

        entity.ConfigureLoanTerms(loanType, 9.5m, 5, outstanding);
        return entity;
    }
}
