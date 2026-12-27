using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Finance.Services;

public sealed record LoanScopeSummary(
    int ActiveCount,
    decimal TotalOutstanding,
    decimal MonthlyEmiTotal);

public sealed record LoanLedgerRollup(
    LoanScopeSummary Business,
    LoanScopeSummary Personal);

public static class LoanLedgerCalculator
{
    public static OwnershipScope DefaultScopeFor(LoanType loanType) => loanType switch
    {
        LoanType.BusinessLoan or LoanType.Overdraft or LoanType.EquipmentLoan => OwnershipScope.Business,
        _ => OwnershipScope.Personal
    };

    public static string MaskReferenceNumber(string? referenceNumber)
    {
        if (string.IsNullOrWhiteSpace(referenceNumber))
        {
            return "-";
        }

        var trimmed = referenceNumber.Trim();
        if (trimmed.Length <= 4)
        {
            return new string('•', trimmed.Length);
        }

        return string.Concat(new string('•', trimmed.Length - 4), trimmed[^4..]);
    }

    public static LoanLedgerRollup CalculateRollup(IEnumerable<FinancialCommitment> commitments)
    {
        ArgumentNullException.ThrowIfNull(commitments);

        var loans = commitments
            .Where(c => c.CommitmentType == CommitmentType.Loan)
            .ToList();

        return new LoanLedgerRollup(
            Business: BuildScopeSummary(loans.Where(c => c.OwnershipScope == OwnershipScope.Business)),
            Personal: BuildScopeSummary(loans.Where(c => c.OwnershipScope == OwnershipScope.Personal)));
    }

    public static IReadOnlyList<FinancialCommitment> GetBusinessPnLEligibleLoans(IEnumerable<FinancialCommitment> commitments)
    {
        ArgumentNullException.ThrowIfNull(commitments);

        return commitments
            .Where(c => c.CommitmentType == CommitmentType.Loan
                        && c.OwnershipScope == OwnershipScope.Business
                        && c.Status != CommitmentStatus.Cancelled)
            .ToList();
    }

    private static LoanScopeSummary BuildScopeSummary(IEnumerable<FinancialCommitment> scopeLoans)
    {
        var activeCount = 0;
        var totalOutstanding = 0m;
        var monthlyEmiTotal = 0m;

        foreach (var loan in scopeLoans)
        {
            if (loan.Status == CommitmentStatus.Active)
            {
                activeCount++;
                monthlyEmiTotal += loan.InstalmentAmount;
                totalOutstanding += loan.OutstandingBalance ?? loan.TotalValue;
            }
            else if (loan.Status == CommitmentStatus.Paused)
            {
                totalOutstanding += loan.OutstandingBalance ?? loan.TotalValue;
            }
        }

        return new LoanScopeSummary(activeCount, totalOutstanding, monthlyEmiTotal);
    }
}
