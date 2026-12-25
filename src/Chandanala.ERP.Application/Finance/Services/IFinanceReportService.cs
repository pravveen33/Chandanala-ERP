using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Application.Finance.Services;

public interface IFinanceReportService
{
    Task<TrialBalanceReport> GetTrialBalanceAsync(DateOnly asOfDate, CancellationToken ct = default);

    Task<ProfitAndLossReport> GetProfitAndLossAsync(DateOnly fromDate, DateOnly toDate, CancellationToken ct = default);
}

public sealed record TrialBalanceRow(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    AccountType AccountType,
    NormalBalance NormalBalance,
    decimal Debit,
    decimal Credit,
    decimal NetBalance);

public sealed record TrialBalanceReport(
    DateOnly AsOfDate,
    IReadOnlyList<TrialBalanceRow> Rows,
    decimal TotalDebit,
    decimal TotalCredit,
    bool IsBalanced);

public sealed record ProfitAndLossRow(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    AccountType AccountType,
    decimal Debit,
    decimal Credit,
    decimal Amount);

public sealed record ProfitAndLossReport(
    DateOnly FromDate,
    DateOnly ToDate,
    IReadOnlyList<ProfitAndLossRow> IncomeRows,
    IReadOnlyList<ProfitAndLossRow> ExpenseRows,
    decimal TotalIncome,
    decimal TotalExpenses,
    decimal NetProfit);
