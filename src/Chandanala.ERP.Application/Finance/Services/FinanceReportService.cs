using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Finance.Services;

public sealed class FinanceReportService : IFinanceReportService
{
    private readonly IFinanceDbContext _financeDb;

    public FinanceReportService(IFinanceDbContext financeDb)
    {
        _financeDb = financeDb ?? throw new ArgumentNullException(nameof(financeDb));
    }

    public async Task<TrialBalanceReport> GetTrialBalanceAsync(DateOnly asOfDate, CancellationToken ct = default)
    {
        var postedEntryIds = await _financeDb.JournalEntries
            .AsNoTracking()
            .Where(j => (j.Status == JournalEntryStatus.Posted || j.Status == JournalEntryStatus.Reversed)
                        && j.EntryDate <= asOfDate)
            .Select(j => j.Id)
            .ToListAsync(ct);

        if (postedEntryIds.Count == 0)
        {
            return new TrialBalanceReport(asOfDate, [], 0m, 0m, true);
        }

        var lines = await _financeDb.JournalEntryLines
            .AsNoTracking()
            .Where(l => postedEntryIds.Contains(l.JournalEntryId))
            .ToListAsync(ct);

        var accountsById = await _financeDb.ChartOfAccounts
            .AsNoTracking()
            .ToDictionaryAsync(a => a.Id, ct);

        var rows = lines
            .GroupBy(l => l.AccountId)
            .Select(g =>
            {
                accountsById.TryGetValue(g.Key, out var account);
                var debit = g.Sum(x => x.DebitAmount);
                var credit = g.Sum(x => x.CreditAmount);
                return new TrialBalanceRow(
                    AccountId: g.Key,
                    AccountCode: account?.Code ?? g.Key.ToString("N")[..8],
                    AccountName: account?.Name ?? "Unknown Account",
                    AccountType: account?.AccountType ?? AccountType.Asset,
                    NormalBalance: account?.NormalBalance ?? NormalBalance.Debit,
                    Debit: debit,
                    Credit: credit,
                    NetBalance: debit - credit);
            })
            .Where(r => r.Debit != 0m || r.Credit != 0m)
            .OrderBy(r => r.AccountCode, StringComparer.Ordinal)
            .ThenBy(r => r.AccountName, StringComparer.Ordinal)
            .ToList();

        var totalDebit = rows.Sum(r => r.Debit);
        var totalCredit = rows.Sum(r => r.Credit);

        return new TrialBalanceReport(
            AsOfDate: asOfDate,
            Rows: rows,
            TotalDebit: totalDebit,
            TotalCredit: totalCredit,
            IsBalanced: totalDebit == totalCredit);
    }

    public async Task<ProfitAndLossReport> GetProfitAndLossAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken ct = default)
    {
        if (fromDate > toDate)
        {
            throw new ArgumentException("From date cannot be later than to date.", nameof(fromDate));
        }

        var postedEntryIds = await _financeDb.JournalEntries
            .AsNoTracking()
            .Where(j => (j.Status == JournalEntryStatus.Posted || j.Status == JournalEntryStatus.Reversed)
                        && j.EntryDate >= fromDate
                        && j.EntryDate <= toDate)
            .Select(j => j.Id)
            .ToListAsync(ct);

        if (postedEntryIds.Count == 0)
        {
            return new ProfitAndLossReport(fromDate, toDate, [], [], 0m, 0m, 0m);
        }

        var lines = await _financeDb.JournalEntryLines
            .AsNoTracking()
            .Where(l => postedEntryIds.Contains(l.JournalEntryId))
            .ToListAsync(ct);

        var accountsById = await _financeDb.ChartOfAccounts
            .AsNoTracking()
            .ToDictionaryAsync(a => a.Id, ct);

        var incomeRows = new List<ProfitAndLossRow>();
        var expenseRows = new List<ProfitAndLossRow>();

        foreach (var group in lines.GroupBy(l => l.AccountId))
        {
            if (!accountsById.TryGetValue(group.Key, out var account))
            {
                continue;
            }

            if (account.AccountType is not (AccountType.Revenue or AccountType.Expense))
            {
                continue;
            }

            var debit = group.Sum(x => x.DebitAmount);
            var credit = group.Sum(x => x.CreditAmount);

            if (debit == 0m && credit == 0m)
            {
                continue;
            }

            var amount = account.AccountType == AccountType.Revenue
                ? credit - debit
                : debit - credit;

            var row = new ProfitAndLossRow(
                AccountId: account.Id,
                AccountCode: account.Code,
                AccountName: account.Name,
                AccountType: account.AccountType,
                Debit: debit,
                Credit: credit,
                Amount: amount);

            if (account.AccountType == AccountType.Revenue)
            {
                incomeRows.Add(row);
            }
            else
            {
                expenseRows.Add(row);
            }
        }

        var orderedIncome = incomeRows
            .OrderBy(r => r.AccountCode, StringComparer.Ordinal)
            .ThenBy(r => r.AccountName, StringComparer.Ordinal)
            .ToList();

        var orderedExpenses = expenseRows
            .OrderBy(r => r.AccountCode, StringComparer.Ordinal)
            .ThenBy(r => r.AccountName, StringComparer.Ordinal)
            .ToList();

        var totalIncome = orderedIncome.Sum(r => r.Amount);
        var totalExpenses = orderedExpenses.Sum(r => r.Amount);

        return new ProfitAndLossReport(
            FromDate: fromDate,
            ToDate: toDate,
            IncomeRows: orderedIncome,
            ExpenseRows: orderedExpenses,
            TotalIncome: totalIncome,
            TotalExpenses: totalExpenses,
            NetProfit: totalIncome - totalExpenses);
    }
}
