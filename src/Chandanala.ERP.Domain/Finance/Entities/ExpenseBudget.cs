using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class ExpenseBudget : AuditableEntity
{
    private ExpenseBudget()
    {
    }

    public Guid ExpenseAccountId { get; private set; }

    public string FiscalYear { get; private set; } = string.Empty;

    public int? Month { get; private set; }

    public decimal BudgetAmount { get; private set; }

    public bool IsActive { get; private set; } = true;

    public static ExpenseBudget Create(
        Guid expenseAccountId,
        string fiscalYear,
        int? month,
        decimal budgetAmount)
    {
        if (expenseAccountId == Guid.Empty)
            throw new ArgumentException("ExpenseAccountId is required.", nameof(expenseAccountId));

        if (string.IsNullOrWhiteSpace(fiscalYear))
            throw new ArgumentException("FiscalYear is required.", nameof(fiscalYear));

        if (month is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(month), "Month must be between 1 and 12, or null for annual budget.");

        if (budgetAmount < 0m)
            throw new ArgumentOutOfRangeException(nameof(budgetAmount), "BudgetAmount cannot be negative.");

        return new ExpenseBudget
        {
            ExpenseAccountId = expenseAccountId,
            FiscalYear = fiscalYear.Trim(),
            Month = month,
            BudgetAmount = budgetAmount,
            IsActive = true
        };
    }
}
