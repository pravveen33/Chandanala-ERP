using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Finance.Services;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Finance;

public sealed class FinanceReportServiceTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetTrialBalanceAsync_IncludesOnlyPostedEntriesOnOrBeforeAsOfDate_AndReportsBalanced()
    {
        var db = new FakeFinanceDbContext();
        var cash = ChartOfAccount.Create("1001", "Cash on Hand", AccountType.Asset, NormalBalance.Debit);
        var sales = ChartOfAccount.Create("4001", "Pharmacy Sales", AccountType.Revenue, NormalBalance.Credit);
        var rent = ChartOfAccount.Create("5001", "Shop Rent", AccountType.Expense, NormalBalance.Debit);
        db.ChartOfAccounts.Add(cash);
        db.ChartOfAccounts.Add(sales);
        db.ChartOfAccounts.Add(rent);

        var periodId = Guid.NewGuid();
        var clock = new FixedTimeProvider(FixedNow);

        // Posted entry on 2026-12-10
        var posted1 = JournalEntry.Create("JV-001", new DateOnly(2026, 12, 10), periodId, "Sales", "Daily sales");
        AddPostedEntry(db, posted1, clock,
            (cash.Id, 1500m, 0m),
            (sales.Id, 0m, 1500m));

        // Draft entry on 2026-12-10 (must be excluded)
        var draft = JournalEntry.Create("JV-002", new DateOnly(2026, 12, 10), periodId, "Expense", "Draft rent");
        var dLine1 = draft.AddLine(rent.Id, 500m, 0m);
        var dLine2 = draft.AddLine(cash.Id, 0m, 500m);
        db.JournalEntries.Add(draft);
        db.JournalEntryLines.Add(dLine1);
        db.JournalEntryLines.Add(dLine2);

        // Posted entry after asOfDate (must be excluded)
        var futurePosted = JournalEntry.Create("JV-003", new DateOnly(2026, 12, 20), periodId, "Expense", "Future rent");
        AddPostedEntry(db, futurePosted, clock,
            (rent.Id, 800m, 0m),
            (cash.Id, 0m, 800m));

        var service = new FinanceReportService(db);
        var report = await service.GetTrialBalanceAsync(new DateOnly(2026, 12, 15));

        Assert.True(report.IsBalanced);
        Assert.Equal(1500m, report.TotalDebit);
        Assert.Equal(1500m, report.TotalCredit);
        Assert.Equal(2, report.Rows.Count);
        Assert.DoesNotContain(report.Rows, r => r.AccountId == rent.Id);
    }

    [Fact]
    public async Task GetTrialBalanceAsync_DetectsUnbalancedLedger()
    {
        var db = new FakeFinanceDbContext();
        var cash = ChartOfAccount.Create("1001", "Cash on Hand", AccountType.Asset, NormalBalance.Debit);
        var sales = ChartOfAccount.Create("4001", "Pharmacy Sales", AccountType.Revenue, NormalBalance.Credit);
        db.ChartOfAccounts.Add(cash);
        db.ChartOfAccounts.Add(sales);

        var periodId = Guid.NewGuid();
        var clock = new FixedTimeProvider(FixedNow);

        var entry = JournalEntry.Create("JV-010", new DateOnly(2026, 12, 10), periodId, "Sales", "Corrupted entry");
        var l1 = entry.AddLine(cash.Id, 1000m, 0m);
        var l2 = entry.AddLine(sales.Id, 0m, 1000m);
        entry.Post(clock, "tester");
        db.JournalEntries.Add(entry);
        // Simulate missing credit line in persistence
        db.JournalEntryLines.Add(l1);

        var service = new FinanceReportService(db);
        var report = await service.GetTrialBalanceAsync(new DateOnly(2026, 12, 31));

        Assert.False(report.IsBalanced);
        Assert.Equal(1000m, report.TotalDebit);
        Assert.Equal(0m, report.TotalCredit);
    }

    [Fact]
    public async Task GetProfitAndLossAsync_ComputesIncomeExpensesAndNetProfit_OverInclusiveDateRange()
    {
        var db = new FakeFinanceDbContext();
        var cash = ChartOfAccount.Create("1001", "Cash on Hand", AccountType.Asset, NormalBalance.Debit);
        var sales = ChartOfAccount.Create("4001", "Pharmacy Sales", AccountType.Revenue, NormalBalance.Credit);
        var otherIncome = ChartOfAccount.Create("4002", "Misc Income", AccountType.Revenue, NormalBalance.Credit);
        var rent = ChartOfAccount.Create("5001", "Shop Rent", AccountType.Expense, NormalBalance.Debit);
        db.ChartOfAccounts.Add(cash);
        db.ChartOfAccounts.Add(sales);
        db.ChartOfAccounts.Add(otherIncome);
        db.ChartOfAccounts.Add(rent);

        var periodId = Guid.NewGuid();
        var clock = new FixedTimeProvider(FixedNow);

        // Before range (excluded)
        var before = JournalEntry.Create("JV-100", new DateOnly(2026, 11, 30), periodId, "Sales", "Nov sales");
        AddPostedEntry(db, before, clock, (cash.Id, 5000m, 0m), (sales.Id, 0m, 5000m));

        // On fromDate (included)
        var inRange1 = JournalEntry.Create("JV-101", new DateOnly(2026, 12, 1), periodId, "Sales", "Dec 1 sales");
        AddPostedEntry(db, inRange1, clock, (cash.Id, 2000m, 0m), (sales.Id, 0m, 2000m));

        // On toDate (included)
        var inRange2 = JournalEntry.Create("JV-102", new DateOnly(2026, 12, 31), periodId, "Sales", "Dec 31 misc");
        AddPostedEntry(db, inRange2, clock, (cash.Id, 500m, 0m), (otherIncome.Id, 0m, 500m));

        // Expense in range (included)
        var exp = JournalEntry.Create("JV-103", new DateOnly(2026, 12, 15), periodId, "Expense", "Dec rent");
        AddPostedEntry(db, exp, clock, (rent.Id, 900m, 0m), (cash.Id, 0m, 900m));

        // Draft expense in range (excluded)
        var draftExp = JournalEntry.Create("JV-104", new DateOnly(2026, 12, 16), periodId, "Expense", "Draft");
        var dl1 = draftExp.AddLine(rent.Id, 300m, 0m);
        var dl2 = draftExp.AddLine(cash.Id, 0m, 300m);
        db.JournalEntries.Add(draftExp);
        db.JournalEntryLines.Add(dl1);
        db.JournalEntryLines.Add(dl2);

        var service = new FinanceReportService(db);
        var report = await service.GetProfitAndLossAsync(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

        Assert.Equal(2, report.IncomeRows.Count);
        Assert.Single(report.ExpenseRows);
        Assert.Equal(2500m, report.TotalIncome);
        Assert.Equal(900m, report.TotalExpenses);
        Assert.Equal(1600m, report.NetProfit);
    }

    [Fact]
    public async Task GetProfitAndLossAsync_RejectsInvalidDateRange()
    {
        var db = new FakeFinanceDbContext();
        var service = new FinanceReportService(db);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetProfitAndLossAsync(new DateOnly(2026, 12, 31), new DateOnly(2026, 12, 1)));
    }

    [Fact]
    public async Task ReversedEntry_NetsToZeroInBothTrialBalanceAndProfitAndLoss()
    {
        var db = new FakeFinanceDbContext();
        var cash = ChartOfAccount.Create("1001", "Cash on Hand", AccountType.Asset, NormalBalance.Debit);
        var sales = ChartOfAccount.Create("4001", "Pharmacy Sales", AccountType.Revenue, NormalBalance.Credit);
        db.ChartOfAccounts.Add(cash);
        db.ChartOfAccounts.Add(sales);

        var periodId = Guid.NewGuid();
        var clock = new FixedTimeProvider(FixedNow);

        var original = JournalEntry.Create("JV-200", new DateOnly(2026, 12, 10), periodId, "Sales", "Erroneous sale");
        AddPostedEntry(db, original, clock, (cash.Id, 1200m, 0m), (sales.Id, 0m, 1200m));

        var reversal = original.CreateReversal("JV-201", new DateOnly(2026, 12, 11), periodId, "Reversal of JV-200", clock, "tester");
        db.JournalEntries.Add(reversal);
        foreach (var line in reversal.Lines)
        {
            db.JournalEntryLines.Add(line);
        }

        var service = new FinanceReportService(db);
        var tb = await service.GetTrialBalanceAsync(new DateOnly(2026, 12, 31));
        var pnl = await service.GetProfitAndLossAsync(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

        Assert.True(tb.IsBalanced);
        Assert.Equal(2400m, tb.TotalDebit);
        Assert.Equal(2400m, tb.TotalCredit);
        Assert.All(tb.Rows, r => Assert.Equal(0m, r.NetBalance));

        Assert.Equal(0m, pnl.TotalIncome);
        Assert.Equal(0m, pnl.TotalExpenses);
        Assert.Equal(0m, pnl.NetProfit);
    }

    [Fact]
    public async Task EmptyLedger_ReturnsEmptyRowsAndZeroTotals()
    {
        var db = new FakeFinanceDbContext();
        var service = new FinanceReportService(db);

        var tb = await service.GetTrialBalanceAsync(new DateOnly(2026, 12, 31));
        var pnl = await service.GetProfitAndLossAsync(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

        Assert.Empty(tb.Rows);
        Assert.Equal(0m, tb.TotalDebit);
        Assert.Equal(0m, tb.TotalCredit);
        Assert.True(tb.IsBalanced);

        Assert.Empty(pnl.IncomeRows);
        Assert.Empty(pnl.ExpenseRows);
        Assert.Equal(0m, pnl.TotalIncome);
        Assert.Equal(0m, pnl.TotalExpenses);
        Assert.Equal(0m, pnl.NetProfit);
    }

    [Fact]
    public async Task GetTrialBalanceAsync_CreditNormalLiabilityAndEquity_ProduceNegativeNetBalance()
    {
        var db = new FakeFinanceDbContext();
        var cash = ChartOfAccount.Create("1001", "Cash on Hand", AccountType.Asset, NormalBalance.Debit);
        var ap = ChartOfAccount.Create("2001", "Accounts Payable", AccountType.Liability, NormalBalance.Credit);
        var equity = ChartOfAccount.Create("3001", "Owner Capital", AccountType.Equity, NormalBalance.Credit);
        db.ChartOfAccounts.Add(cash);
        db.ChartOfAccounts.Add(ap);
        db.ChartOfAccounts.Add(equity);

        var periodId = Guid.NewGuid();
        var clock = new FixedTimeProvider(FixedNow);

        var entry = JournalEntry.Create("JV-300", new DateOnly(2026, 12, 5), periodId, "Finance", "Capital & payable");
        AddPostedEntry(db, entry, clock,
            (cash.Id, 5000m, 0m),
            (ap.Id, 0m, 2000m),
            (equity.Id, 0m, 3000m));

        var service = new FinanceReportService(db);
        var tb = await service.GetTrialBalanceAsync(new DateOnly(2026, 12, 31));

        Assert.True(tb.IsBalanced);
        Assert.Equal(5000m, tb.Rows.Single(r => r.AccountId == cash.Id).NetBalance);
        Assert.Equal(-2000m, tb.Rows.Single(r => r.AccountId == ap.Id).NetBalance);
        Assert.Equal(-3000m, tb.Rows.Single(r => r.AccountId == equity.Id).NetBalance);
    }

    [Fact]
    public async Task GetProfitAndLossAsync_ContraRevenueAndContraExpense_ReduceTotalsProperly()
    {
        var db = new FakeFinanceDbContext();
        var cash = ChartOfAccount.Create("1001", "Cash on Hand", AccountType.Asset, NormalBalance.Debit);
        var sales = ChartOfAccount.Create("4001", "Pharmacy Sales", AccountType.Revenue, NormalBalance.Credit);
        var rent = ChartOfAccount.Create("5001", "Shop Rent", AccountType.Expense, NormalBalance.Debit);
        db.ChartOfAccounts.Add(cash);
        db.ChartOfAccounts.Add(sales);
        db.ChartOfAccounts.Add(rent);

        var periodId = Guid.NewGuid();
        var clock = new FixedTimeProvider(FixedNow);

        var saleEntry = JournalEntry.Create("JV-400", new DateOnly(2026, 12, 10), periodId, "Sales", "Gross sales");
        AddPostedEntry(db, saleEntry, clock, (cash.Id, 1000m, 0m), (sales.Id, 0m, 1000m));

        // Contra-revenue: debit to Revenue (sales return)
        var returnEntry = JournalEntry.Create("JV-401", new DateOnly(2026, 12, 12), periodId, "Sales", "Sales return");
        AddPostedEntry(db, returnEntry, clock, (sales.Id, 150m, 0m), (cash.Id, 0m, 150m));

        var rentEntry = JournalEntry.Create("JV-402", new DateOnly(2026, 12, 14), periodId, "Expense", "Rent paid");
        AddPostedEntry(db, rentEntry, clock, (rent.Id, 600m, 0m), (cash.Id, 0m, 600m));

        // Contra-expense: credit to Expense (rent refund)
        var refundEntry = JournalEntry.Create("JV-403", new DateOnly(2026, 12, 16), periodId, "Expense", "Rent refund");
        AddPostedEntry(db, refundEntry, clock, (cash.Id, 100m, 0m), (rent.Id, 0m, 100m));

        var service = new FinanceReportService(db);
        var pnl = await service.GetProfitAndLossAsync(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

        Assert.Equal(850m, pnl.TotalIncome);
        Assert.Equal(500m, pnl.TotalExpenses);
        Assert.Equal(350m, pnl.NetProfit);
    }

    private static void AddPostedEntry(
        FakeFinanceDbContext db,
        JournalEntry entry,
        TimeProvider clock,
        params (Guid AccountId, decimal Debit, decimal Credit)[] lines)
    {
        var addedLines = new List<JournalEntryLine>();
        foreach (var (accountId, debit, credit) in lines)
        {
            addedLines.Add(entry.AddLine(accountId, debit, credit));
        }

        entry.Post(clock, "tester");
        db.JournalEntries.Add(entry);
        foreach (var line in addedLines)
        {
            db.JournalEntryLines.Add(line);
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeFinanceDbContext : IFinanceDbContext
    {
        public DbSet<ChartOfAccount> ChartOfAccounts { get; } = new InMemoryDbSet<ChartOfAccount>();
        public DbSet<FinancialPeriod> FinancialPeriods { get; } = new InMemoryDbSet<FinancialPeriod>();
        public DbSet<VoucherSequence> VoucherSequences { get; } = new InMemoryDbSet<VoucherSequence>();
        public DbSet<JournalEntry> JournalEntries { get; } = new InMemoryDbSet<JournalEntry>();
        public DbSet<JournalEntryLine> JournalEntryLines { get; } = new InMemoryDbSet<JournalEntryLine>();
        public DbSet<ExpenseEntry> ExpenseEntries { get; } = new InMemoryDbSet<ExpenseEntry>();
        public DbSet<RecurringExpenseSchedule> RecurringExpenseSchedules { get; } = new InMemoryDbSet<RecurringExpenseSchedule>();
        public DbSet<ExpenseBudget> ExpenseBudgets { get; } = new InMemoryDbSet<ExpenseBudget>();
        public DbSet<FinancialCommitment> FinancialCommitments { get; } = new InMemoryDbSet<FinancialCommitment>();
        public DbSet<CommitmentInstalment> CommitmentInstalments { get; } = new InMemoryDbSet<CommitmentInstalment>();
        public DbSet<CommitmentPayment> CommitmentPayments { get; } = new InMemoryDbSet<CommitmentPayment>();
        public DbSet<PaymentVoucher> PaymentVouchers { get; } = new InMemoryDbSet<PaymentVoucher>();
        public DbSet<ReceiptVoucher> ReceiptVouchers { get; } = new InMemoryDbSet<ReceiptVoucher>();
        public DbSet<CreditNote> CreditNotes { get; } = new InMemoryDbSet<CreditNote>();
        public DbSet<DebitNote> DebitNotes { get; } = new InMemoryDbSet<DebitNote>();

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);

        private sealed class InMemoryDbSet<TEntity> : DbSet<TEntity>, IQueryable<TEntity>, IAsyncEnumerable<TEntity>
            where TEntity : class
        {
            private readonly List<TEntity> _data = [];
            private readonly IQueryable<TEntity> _queryable;

            public InMemoryDbSet()
            {
                _queryable = _data.AsQueryable();
            }

            public override Microsoft.EntityFrameworkCore.Metadata.IEntityType EntityType => null!;

            public override Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<TEntity> Add(TEntity entity)
            {
                _data.Add(entity);
                return null!;
            }

            public IEnumerator<TEntity> GetEnumerator() => _data.GetEnumerator();

            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => _data.GetEnumerator();

            public Type ElementType => _queryable.ElementType;

            public Expression Expression => _queryable.Expression;

            public IQueryProvider Provider => new TestAsyncQueryProvider<TEntity>(_queryable.Provider);

            public override IAsyncEnumerator<TEntity> GetAsyncEnumerator(CancellationToken cancellationToken = default)
                => new TestAsyncEnumerator<TEntity>(_data.GetEnumerator());
        }

        private sealed class TestAsyncQueryProvider<TEntity>(IQueryProvider inner) : IAsyncQueryProvider
        {
            public IQueryable CreateQuery(Expression expression)
                => new TestAsyncEnumerable<TEntity>(expression);

            public IQueryable<TElement> CreateQuery<TElement>(Expression expression)
                => new TestAsyncEnumerable<TElement>(expression);

            public object? Execute(Expression expression)
                => inner.Execute(expression);

            public TResult Execute<TResult>(Expression expression)
                => inner.Execute<TResult>(expression);

            public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
            {
                var resultType = typeof(TResult).GetGenericArguments()[0];
                var executionResult = typeof(IQueryProvider)
                    .GetMethod(nameof(IQueryProvider.Execute), 1, [typeof(Expression)])!
                    .MakeGenericMethod(resultType)
                    .Invoke(this, [expression]);

                return (TResult)typeof(Task)
                    .GetMethod(nameof(Task.FromResult))!
                    .MakeGenericMethod(resultType)
                    .Invoke(null, [executionResult])!;
            }
        }

        private sealed class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
        {
            public TestAsyncEnumerable(Expression expression)
                : base(expression)
            {
            }

            public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
                => new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());

            IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);
        }

        private sealed class TestAsyncEnumerator<T>(IEnumerator<T> inner) : IAsyncEnumerator<T>
        {
            public T Current => inner.Current;

            public ValueTask DisposeAsync()
            {
                inner.Dispose();
                return ValueTask.CompletedTask;
            }

            public ValueTask<bool> MoveNextAsync() => ValueTask.FromResult(inner.MoveNext());
        }
    }
}
