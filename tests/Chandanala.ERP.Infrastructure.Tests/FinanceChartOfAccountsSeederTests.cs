using Chandanala.ERP.Domain.Finance.Enums;
using Chandanala.ERP.Infrastructure.Persistence.Seed;

namespace Chandanala.ERP.Infrastructure.Tests;

public sealed class FinanceChartOfAccountsSeederTests
{
    private static readonly HashSet<string> ContraRevenueCodes = ["4090"];
    private static readonly HashSet<string> ContraExpenseCodes = ["5090"];

    [Fact]
    public void GetBaselineAccounts_HasUniqueCodesAndGuids_AndValidNormalBalances()
    {
        var accounts = FinanceChartOfAccountsSeeder.GetBaselineAccounts();

        Assert.Equal(78, accounts.Count);
        Assert.Equal(accounts.Count, accounts.Select(a => a.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(accounts.Count, accounts.Select(a => a.Id).Distinct().Count());
        Assert.All(accounts, a =>
        {
            Assert.True(a.IsSystemAccount);
            Assert.True(a.IsActive);

            var expectedBalance = a.AccountType switch
            {
                AccountType.Asset => NormalBalance.Debit,
                AccountType.Liability => NormalBalance.Credit,
                AccountType.Equity => NormalBalance.Credit,
                AccountType.Revenue => ContraRevenueCodes.Contains(a.Code) ? NormalBalance.Debit : NormalBalance.Credit,
                AccountType.Expense => ContraExpenseCodes.Contains(a.Code) ? NormalBalance.Credit : NormalBalance.Debit,
                _ => throw new InvalidOperationException($"Unexpected account type: {a.AccountType}")
            };

            Assert.Equal(expectedBalance, a.NormalBalance);
        });
    }

    [Fact]
    public void GetBaselineAccounts_IsDeterministicAndIdempotentAcrossRepeatedCalls()
    {
        var firstRun = FinanceChartOfAccountsSeeder.GetMissingAccounts([]);
        Assert.Equal(78, firstRun.Count);

        var secondRun = FinanceChartOfAccountsSeeder.GetMissingAccounts(firstRun.Select(a => a.Code));
        Assert.Empty(secondRun);

        var repeatedBaseline = FinanceChartOfAccountsSeeder.GetBaselineAccounts();
        Assert.Equal(
            firstRun.Select(a => (a.Id, a.Code)),
            repeatedBaseline.Select(a => (a.Id, a.Code)));
    }
}
