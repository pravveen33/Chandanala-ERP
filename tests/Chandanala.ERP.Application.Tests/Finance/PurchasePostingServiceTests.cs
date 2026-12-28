using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Finance.Services;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Finance;

public sealed class PurchasePostingServiceTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly PurchaseDate = new(2026, 12, 28);

    [Fact]
    public async Task PostCompletedPurchaseAsync_CreditPurchase_PostsBalancedPurchasesInputGstAndApWithSupplierPartyId()
    {
        var harness = CreateHarness();
        var purchaseId = Guid.NewGuid();
        var supplierId = Guid.NewGuid();

        var result = await harness.Service.PostCompletedPurchaseAsync(new PostCompletedPurchaseRequest(
            PurchaseId: purchaseId,
            InvoiceNumber: "SUP-INV-001",
            PurchaseDate: PurchaseDate,
            SupplierId: supplierId,
            TaxableAmount: 1000m,
            GstAmount: 120m,
            RoundOff: 0m,
            GrandTotal: 1120m,
            PostedBy: "pharm1",
            PaymentMode: "Credit"));

        Assert.Single(harness.Db.JournalEntries);
        var je = harness.Db.JournalEntries.Single();
        Assert.Equal(JournalEntryStatus.Posted, je.Status);
        Assert.Equal(PurchasePostingService.SourceModuleName, je.SourceModule);
        Assert.Equal(purchaseId, je.SourceEntityId);
        Assert.Equal(1120m, result.TotalAmount);

        var lines = je.Lines.ToList();
        Assert.Equal(lines.Sum(l => l.DebitAmount), lines.Sum(l => l.CreditAmount));
        Assert.Equal(1000m, lines.Single(l => l.AccountId == harness.Accounts["5010"].Id).DebitAmount);
        Assert.Equal(60m, lines.Single(l => l.AccountId == harness.Accounts["1301"].Id).DebitAmount);
        Assert.Equal(60m, lines.Single(l => l.AccountId == harness.Accounts["1302"].Id).DebitAmount);

        var apLine = lines.Single(l => l.AccountId == harness.Accounts["2100"].Id);
        Assert.Equal(1120m, apLine.CreditAmount);
        Assert.Equal(PartyType.Supplier, apLine.PartyType);
        Assert.Equal(supplierId, apLine.PartyId);
    }

    [Fact]
    public async Task PostCompletedPurchaseAsync_InterStateCashAndBank_PostsBalancedInputIgst()
    {
        var harness = CreateHarness();
        var cashPurchaseId = Guid.NewGuid();
        var bankPurchaseId = Guid.NewGuid();
        var supplierId = Guid.NewGuid();

        await harness.Service.PostCompletedPurchaseAsync(new PostCompletedPurchaseRequest(
            PurchaseId: cashPurchaseId,
            InvoiceNumber: "SUP-INV-002",
            PurchaseDate: PurchaseDate,
            SupplierId: supplierId,
            TaxableAmount: 500m,
            GstAmount: 90m,
            RoundOff: 0m,
            GrandTotal: 590m,
            PostedBy: "pharm1",
            PaymentMode: "Cash",
            IsInterState: true));

        await harness.Service.PostCompletedPurchaseAsync(new PostCompletedPurchaseRequest(
            PurchaseId: bankPurchaseId,
            InvoiceNumber: "SUP-INV-003",
            PurchaseDate: PurchaseDate,
            SupplierId: supplierId,
            TaxableAmount: 200m,
            GstAmount: 24m,
            RoundOff: 0m,
            GrandTotal: 224m,
            PostedBy: "pharm1",
            PaymentMode: "Bank",
            IsInterState: true));

        var cashJe = harness.Db.JournalEntries.Single(j => j.SourceEntityId == cashPurchaseId);
        Assert.Equal(500m, cashJe.Lines.Single(l => l.AccountId == harness.Accounts["5010"].Id).DebitAmount);
        Assert.Equal(90m, cashJe.Lines.Single(l => l.AccountId == harness.Accounts["1303"].Id).DebitAmount);
        Assert.Equal(590m, cashJe.Lines.Single(l => l.AccountId == harness.Accounts["1010"].Id).CreditAmount);

        var bankJe = harness.Db.JournalEntries.Single(j => j.SourceEntityId == bankPurchaseId);
        Assert.Equal(200m, bankJe.Lines.Single(l => l.AccountId == harness.Accounts["5010"].Id).DebitAmount);
        Assert.Equal(24m, bankJe.Lines.Single(l => l.AccountId == harness.Accounts["1303"].Id).DebitAmount);
        Assert.Equal(224m, bankJe.Lines.Single(l => l.AccountId == harness.Accounts["1020"].Id).CreditAmount);
    }

    [Fact]
    public async Task PostCompletedPurchaseAsync_DuplicatePurchase_ThrowsAndDoesNotPostTwice()
    {
        var harness = CreateHarness();
        var purchaseId = Guid.NewGuid();
        var req = new PostCompletedPurchaseRequest(
            purchaseId, "SUP-INV-004", PurchaseDate, Guid.NewGuid(), 100m, 12m, 0m, 112m, "pharm1");

        await harness.Service.PostCompletedPurchaseAsync(req);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Service.PostCompletedPurchaseAsync(req));
        Assert.Contains("already posted", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(harness.Db.JournalEntries);
    }

    [Fact]
    public async Task PostCompletedPurchaseAsync_ClosedFinancialPeriod_Throws()
    {
        var harness = CreateHarness(closePeriod: true);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Service.PostCompletedPurchaseAsync(new PostCompletedPurchaseRequest(
                Guid.NewGuid(), "SUP-INV-005", PurchaseDate, Guid.NewGuid(), 100m, 12m, 0m, 112m, "pharm1")));

        Assert.Contains("closed", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(harness.Db.JournalEntries);
    }

    private static Harness CreateHarness(bool closePeriod = false)
    {
        var db = new FakeFinanceDbContext();
        var accounts = new Dictionary<string, ChartOfAccount>(StringComparer.OrdinalIgnoreCase)
        {
            ["1010"] = ChartOfAccount.Create("1010", "Cash in Hand", AccountType.Asset, NormalBalance.Debit, isSystemAccount: true),
            ["1020"] = ChartOfAccount.Create("1020", "Primary Bank Account", AccountType.Asset, NormalBalance.Debit, isSystemAccount: true),
            ["1301"] = ChartOfAccount.Create("1301", "Input CGST", AccountType.Asset, NormalBalance.Debit, isSystemAccount: true),
            ["1302"] = ChartOfAccount.Create("1302", "Input SGST", AccountType.Asset, NormalBalance.Debit, isSystemAccount: true),
            ["1303"] = ChartOfAccount.Create("1303", "Input IGST", AccountType.Asset, NormalBalance.Debit, isSystemAccount: true),
            ["2100"] = ChartOfAccount.Create("2100", "Accounts Payable", AccountType.Liability, NormalBalance.Credit, isSystemAccount: true),
            ["5010"] = ChartOfAccount.Create("5010", "Medicine Purchases", AccountType.Expense, NormalBalance.Debit, isSystemAccount: true),
            ["6560"] = ChartOfAccount.Create("6560", "Miscellaneous Expenses", AccountType.Expense, NormalBalance.Debit, isSystemAccount: true)
        };
        db.ChartOfAccounts.AddRange(accounts.Values);

        var period = FinancialPeriod.Create("FY26-27", new DateOnly(2026, 4, 1), new DateOnly(2027, 3, 31));
        if (closePeriod)
        {
            period.Close(new FixedTimeProvider(FixedNow), "admin");
        }
        db.FinancialPeriods.Add(period);
        db.VoucherSequences.Add(VoucherSequence.Create(VoucherType.JV, "JV", "2627"));

        var service = new PurchasePostingService(db, new FixedTimeProvider(FixedNow));
        return new Harness(db, accounts, service);
    }

    private sealed record Harness(
        FakeFinanceDbContext Db,
        IReadOnlyDictionary<string, ChartOfAccount> Accounts,
        PurchasePostingService Service);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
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
    }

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
        public Type ElementType => _queryable.ElementType;
        public Expression Expression => _queryable.Expression;
        public IQueryProvider Provider => new TestAsyncQueryProvider<TEntity>(_queryable.Provider);

        public override Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<TEntity> Add(TEntity entity)
        {
            _data.Add(entity);
            return null!;
        }

        public override void AddRange(params TEntity[] entities) => _data.AddRange(entities);
        public override void AddRange(IEnumerable<TEntity> entities) => _data.AddRange(entities);

        public IEnumerator<TEntity> GetEnumerator() => _data.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => _data.GetEnumerator();
        public new IAsyncEnumerator<TEntity> GetAsyncEnumerator(CancellationToken cancellationToken = default)
            => new TestAsyncEnumerator<TEntity>(_data.GetEnumerator());
    }

    private sealed class TestAsyncQueryProvider<TEntity>(IQueryProvider inner) : IAsyncQueryProvider
    {
        public IQueryable CreateQuery(Expression expression) => new TestAsyncEnumerable<TEntity>(expression);
        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new TestAsyncEnumerable<TElement>(expression);
        public object? Execute(Expression expression) => inner.Execute(expression);
        public TResult Execute<TResult>(Expression expression) => inner.Execute<TResult>(expression);
        public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
        {
            var expectedResultType = typeof(TResult).GetGenericArguments()[0];
            var result = typeof(IQueryProvider)
                .GetMethod(nameof(IQueryProvider.Execute), 1, [typeof(Expression)])!
                .MakeGenericMethod(expectedResultType)
                .Invoke(inner, [expression]);

            return (TResult)typeof(Task).GetMethod(nameof(Task.FromResult))!
                .MakeGenericMethod(expectedResultType)
                .Invoke(null, [result])!;
        }
    }

    private sealed class TestAsyncEnumerable<T>(Expression expression) : EnumerableQuery<T>(expression), IAsyncEnumerable<T>, IQueryable<T>
    {
        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
            => new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
        IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);
    }

    private sealed class TestAsyncEnumerator<T>(IEnumerator<T> inner) : IAsyncEnumerator<T>
    {
        public T Current => inner.Current;
        public ValueTask<bool> MoveNextAsync() => ValueTask.FromResult(inner.MoveNext());
        public ValueTask DisposeAsync()
        {
            inner.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
