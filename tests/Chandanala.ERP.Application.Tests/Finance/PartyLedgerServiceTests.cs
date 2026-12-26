using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Finance.Ledgers;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Finance;

public sealed class PartyLedgerServiceTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 26, 11, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetCustomerLedgerAsync_ComputesRunningDrBalance_AndMarksOverpaymentAsCrAdvance()
    {
        var (db, ar, _, cash, sales, _, service) = CreateHarness();
        var customerId = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var clock = new FixedTimeProvider(FixedNow);

        // Credit sale: Debit AR 1000
        var inv = JournalEntry.Create("SI-001", new DateOnly(2026, 12, 10), periodId, "Sales", "Credit sale");
        AddPosted(db, inv, clock,
            (ar.Id, 1000m, 0m, PartyType.Customer, customerId),
            (sales.Id, 0m, 1000m, null, null));

        // Partial receipt: Credit AR 400 -> 600 Dr
        var rec1 = JournalEntry.Create("REC-001", new DateOnly(2026, 12, 12), periodId, "Finance", "Part payment");
        AddPosted(db, rec1, clock,
            (cash.Id, 400m, 0m, null, null),
            (ar.Id, 0m, 400m, PartyType.Customer, customerId));

        var mid = await service.GetCustomerLedgerAsync(customerId, toDate: new DateOnly(2026, 12, 12));
        Assert.Equal(600m, mid.ClosingBalance);
        Assert.Equal("Dr", mid.BalanceSide);
        Assert.False(mid.IsAdvance);
        Assert.Equal(2, mid.Entries.Count);
        Assert.Equal(1000m, mid.Entries[0].RunningBalance);
        Assert.Equal(600m, mid.Entries[1].RunningBalance);

        // Overpayment: Credit AR 800 -> 200 Cr (Advance)
        var rec2 = JournalEntry.Create("REC-002", new DateOnly(2026, 12, 15), periodId, "Finance", "Advance receipt");
        AddPosted(db, rec2, clock,
            (cash.Id, 800m, 0m, null, null),
            (ar.Id, 0m, 800m, PartyType.Customer, customerId));

        var finalStmt = await service.GetCustomerLedgerAsync(customerId);
        Assert.Equal(200m, finalStmt.ClosingBalance);
        Assert.Equal("Cr", finalStmt.BalanceSide);
        Assert.True(finalStmt.IsAdvance);
    }

    [Fact]
    public async Task GetSupplierLedgerAsync_ComputesRunningCrBalance_AndMarksAdvancePaymentAsDrAdvance()
    {
        var (db, _, ap, cash, _, purchases, service) = CreateHarness();
        var supplierId = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var clock = new FixedTimeProvider(FixedNow);

        // Credit purchase: Credit AP 1500
        var pi = JournalEntry.Create("PI-001", new DateOnly(2026, 12, 10), periodId, "Procurement", "Stock purchase");
        AddPosted(db, pi, clock,
            (purchases.Id, 1500m, 0m, null, null),
            (ap.Id, 0m, 1500m, PartyType.Supplier, supplierId));

        // Partial payment: Debit AP 900 -> 600 Cr
        var pay1 = JournalEntry.Create("PAY-001", new DateOnly(2026, 12, 12), periodId, "Finance", "Part payment");
        AddPosted(db, pay1, clock,
            (ap.Id, 900m, 0m, PartyType.Supplier, supplierId),
            (cash.Id, 0m, 900m, null, null));

        var mid = await service.GetSupplierLedgerAsync(supplierId, toDate: new DateOnly(2026, 12, 12));
        Assert.Equal(600m, mid.ClosingBalance);
        Assert.Equal("Cr", mid.BalanceSide);
        Assert.False(mid.IsAdvance);

        // Advance payment: Debit AP 1000 -> 400 Dr (Advance)
        var pay2 = JournalEntry.Create("PAY-002", new DateOnly(2026, 12, 15), periodId, "Finance", "Advance to supplier");
        AddPosted(db, pay2, clock,
            (ap.Id, 1000m, 0m, PartyType.Supplier, supplierId),
            (cash.Id, 0m, 1000m, null, null));

        var finalStmt = await service.GetSupplierLedgerAsync(supplierId);
        Assert.Equal(400m, finalStmt.ClosingBalance);
        Assert.Equal("Dr", finalStmt.BalanceSide);
        Assert.True(finalStmt.IsAdvance);
    }

    [Fact]
    public async Task ReconcileControlAccountAsync_DetectsZeroVarianceWhenMatched_AndNonZeroWhenUntaggedLineHitsControlAccount()
    {
        var (db, ar, ap, cash, sales, purchases, service) = CreateHarness();
        var customerId = Guid.NewGuid();
        var supplierId = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var clock = new FixedTimeProvider(FixedNow);

        // Tagged AR entry
        var si = JournalEntry.Create("SI-010", new DateOnly(2026, 12, 10), periodId, "Sales", "Tagged sale");
        AddPosted(db, si, clock,
            (ar.Id, 1000m, 0m, PartyType.Customer, customerId),
            (sales.Id, 0m, 1000m, null, null));

        // Tagged AP entry
        var pi = JournalEntry.Create("PI-010", new DateOnly(2026, 12, 10), periodId, "Procurement", "Tagged purchase");
        AddPosted(db, pi, clock,
            (purchases.Id, 700m, 0m, null, null),
            (ap.Id, 0m, 700m, PartyType.Supplier, supplierId));

        var arClean = await service.ReconcileControlAccountAsync(PartyLedgerService.AccountsReceivableCode);
        Assert.True(arClean.IsReconciled);
        Assert.Equal(0m, arClean.Variance);
        Assert.Equal(1000m, arClean.GlBalance);
        Assert.Equal(1000m, arClean.SubLedgerTotal);

        var apClean = await service.ReconcileControlAccountAsync(PartyLedgerService.AccountsPayableCode);
        Assert.True(apClean.IsReconciled);
        Assert.Equal(0m, apClean.Variance);

        // Untagged direct JV hitting 1200 AR
        var untagged = JournalEntry.Create("JV-099", new DateOnly(2026, 12, 15), periodId, "Finance", "Untagged AR adjustment");
        AddPosted(db, untagged, clock,
            (ar.Id, 250m, 0m, null, null),
            (sales.Id, 0m, 250m, null, null));

        var arDrift = await service.ReconcileControlAccountAsync(PartyLedgerService.AccountsReceivableCode);
        Assert.False(arDrift.IsReconciled);
        Assert.Equal(1250m, arDrift.GlBalance);
        Assert.Equal(1000m, arDrift.SubLedgerTotal);
        Assert.Equal(250m, arDrift.Variance);
    }

    private static (
        FakeFinanceDbContext Db,
        ChartOfAccount Ar,
        ChartOfAccount Ap,
        ChartOfAccount Cash,
        ChartOfAccount Sales,
        ChartOfAccount Purchases,
        PartyLedgerService Service) CreateHarness()
    {
        var db = new FakeFinanceDbContext();
        var ar = ChartOfAccount.Create("1200", "Accounts Receivable", AccountType.Asset, NormalBalance.Debit);
        var ap = ChartOfAccount.Create("2100", "Accounts Payable", AccountType.Liability, NormalBalance.Credit);
        var cash = ChartOfAccount.Create("1010", "Cash in Hand", AccountType.Asset, NormalBalance.Debit);
        var sales = ChartOfAccount.Create("4010", "Retail Sales", AccountType.Revenue, NormalBalance.Credit);
        var purchases = ChartOfAccount.Create("5010", "Medicine Purchases", AccountType.Expense, NormalBalance.Debit);

        db.ChartOfAccounts.Add(ar);
        db.ChartOfAccounts.Add(ap);
        db.ChartOfAccounts.Add(cash);
        db.ChartOfAccounts.Add(sales);
        db.ChartOfAccounts.Add(purchases);

        return (db, ar, ap, cash, sales, purchases, new PartyLedgerService(db));
    }

    private static void AddPosted(
        FakeFinanceDbContext db,
        JournalEntry entry,
        TimeProvider clock,
        params (Guid AccountId, decimal Debit, decimal Credit, PartyType? PartyType, Guid? PartyId)[] lines)
    {
        var added = new List<JournalEntryLine>();
        foreach (var (accountId, debit, credit, partyType, partyId) in lines)
        {
            added.Add(entry.AddLine(accountId, debit, credit, partyType, partyId));
        }

        entry.Post(clock, "tester");
        db.JournalEntries.Add(entry);
        foreach (var l in added)
        {
            db.JournalEntryLines.Add(l);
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
