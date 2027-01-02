using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Finance.Services;
using Chandanala.ERP.Application.Operations.Sales;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Finance;

public sealed class SalePostingServiceTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly SaleDate = new(2026, 12, 28);

    [Fact]
    public async Task PostCompletedSaleAsync_CashSale_PostsBalancedCashRevenueAndCgstSgst()
    {
        var harness = CreateHarness();
        var saleId = Guid.NewGuid();

        var result = await harness.Service.PostCompletedSaleAsync(new PostCompletedSaleRequest(
            SaleId: saleId,
            InvoiceNumber: "INV-20261228-0001",
            SaleDate: SaleDate,
            Subtotal: 1000m,
            GstAmount: 120m,
            RoundOff: 0m,
            GrandTotal: 1120m,
            PaymentMode: "Cash",
            PostedBy: "pharm1"));

        Assert.Single(harness.Db.JournalEntries);
        var je = harness.Db.JournalEntries.Single();
        Assert.Equal(JournalEntryStatus.Posted, je.Status);
        Assert.Equal(SalePostingService.SourceModuleName, je.SourceModule);
        Assert.Equal(saleId, je.SourceEntityId);
        Assert.Equal(1120m, result.TotalAmount);

        var lines = je.Lines.ToList();
        Assert.Equal(lines.Sum(l => l.DebitAmount), lines.Sum(l => l.CreditAmount));
        Assert.Equal(1120m, lines.Single(l => l.AccountId == harness.Accounts["1010"].Id).DebitAmount);
        Assert.Equal(1000m, lines.Single(l => l.AccountId == harness.Accounts["4010"].Id).CreditAmount);
        Assert.Equal(60m, lines.Single(l => l.AccountId == harness.Accounts["2201"].Id).CreditAmount);
        Assert.Equal(60m, lines.Single(l => l.AccountId == harness.Accounts["2202"].Id).CreditAmount);
    }

    [Fact]
    public async Task PostCompletedSaleAsync_CreditSale_PostsToAccountsReceivableWithPartyId()
    {
        var harness = CreateHarness();
        var saleId = Guid.NewGuid();
        var customerId = Guid.NewGuid();

        await harness.Service.PostCompletedSaleAsync(new PostCompletedSaleRequest(
            SaleId: saleId,
            InvoiceNumber: "INV-20261228-0002",
            SaleDate: SaleDate,
            Subtotal: 500m,
            GstAmount: 90m,
            RoundOff: 0m,
            GrandTotal: 590m,
            PaymentMode: "Credit",
            PostedBy: "pharm1",
            CustomerId: customerId,
            IsInterState: true));

        var je = harness.Db.JournalEntries.Single();
        var arLine = je.Lines.Single(l => l.AccountId == harness.Accounts["1200"].Id);
        Assert.Equal(590m, arLine.DebitAmount);
        Assert.Equal(PartyType.Customer, arLine.PartyType);
        Assert.Equal(customerId, arLine.PartyId);

        var igstLine = je.Lines.Single(l => l.AccountId == harness.Accounts["2203"].Id);
        Assert.Equal(90m, igstLine.CreditAmount);
    }

    [Fact]
    public async Task PostCompletedSaleAsync_DuplicateSale_ThrowsAndDoesNotPostTwice()
    {
        var harness = CreateHarness();
        var saleId = Guid.NewGuid();
        var req = new PostCompletedSaleRequest(
            saleId, "INV-20261228-0003", SaleDate, 100m, 12m, 0m, 112m, "UPI", "pharm1");

        await harness.Service.PostCompletedSaleAsync(req);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Service.PostCompletedSaleAsync(req));
        Assert.Contains("already posted", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(harness.Db.JournalEntries);
    }

    [Fact]
    public async Task PostCompletedSaleAsync_ClosedPeriod_ThrowsWithoutPosting()
    {
        var harness = CreateHarness(isPeriodClosed: true);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            harness.Service.PostCompletedSaleAsync(new PostCompletedSaleRequest(
                Guid.NewGuid(), "INV-20261228-0004", SaleDate, 100m, 12m, 0m, 112m, "Cash", "pharm1")));

        Assert.Contains("closed", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(harness.Db.JournalEntries);
    }

    [Fact]
    public async Task PostCompletedSaleAsync_SplitCashAndUpi_PostsSeparate1010And1020Debits()
    {
        var harness = CreateHarness();
        var saleId = Guid.NewGuid();

        var result = await harness.Service.PostCompletedSaleAsync(new PostCompletedSaleRequest(
            SaleId: saleId,
            InvoiceNumber: "INV-20261228-0005",
            SaleDate: SaleDate,
            Subtotal: 1000m,
            GstAmount: 120m,
            RoundOff: 0.40m,
            GrandTotal: 1120.40m,
            PaymentMode: "Split",
            PostedBy: "pharm1",
            Payments:
            [
                new SalePaymentLegCommand("CASH", 500m, TenderedAmount: 500m),
                new SalePaymentLegCommand("UPI", 620.40m, ReferenceNo: "UTR1234567890")
            ]));

        Assert.Equal(1120.40m, result.TotalAmount);
        var je = harness.Db.JournalEntries.Single();
        var lines = je.Lines.ToList();
        Assert.Equal(lines.Sum(l => l.DebitAmount), lines.Sum(l => l.CreditAmount));
        Assert.Equal(500m, lines.Single(l => l.AccountId == harness.Accounts["1010"].Id).DebitAmount);
        Assert.Equal(620.40m, lines.Single(l => l.AccountId == harness.Accounts["1020"].Id).DebitAmount);
        Assert.Equal(0.40m, lines.Single(l => l.AccountId == harness.Accounts["6560"].Id).CreditAmount);
        Assert.DoesNotContain(lines, l => l.AccountId == harness.Accounts["1200"].Id);
    }

    [Fact]
    public async Task PostCompletedSaleAsync_SplitCashAndCredit_PostsArOnlyForCreditLeg()
    {
        var harness = CreateHarness();
        var saleId = Guid.NewGuid();
        var customerId = Guid.NewGuid();

        await harness.Service.PostCompletedSaleAsync(new PostCompletedSaleRequest(
            SaleId: saleId,
            InvoiceNumber: "INV-20261228-0006",
            SaleDate: SaleDate,
            Subtotal: 1000m,
            GstAmount: 120m,
            RoundOff: 0m,
            GrandTotal: 1120m,
            PaymentMode: "Split",
            PostedBy: "pharm1",
            CustomerId: customerId,
            Payments:
            [
                new SalePaymentLegCommand("CASH", 400m, TenderedAmount: 500m),
                new SalePaymentLegCommand("CREDIT", 720m)
            ]));

        var je = harness.Db.JournalEntries.Single();
        var lines = je.Lines.ToList();
        Assert.Equal(lines.Sum(l => l.DebitAmount), lines.Sum(l => l.CreditAmount));
        Assert.Equal(400m, lines.Single(l => l.AccountId == harness.Accounts["1010"].Id).DebitAmount);

        var arLine = lines.Single(l => l.AccountId == harness.Accounts["1200"].Id);
        Assert.Equal(720m, arLine.DebitAmount);
        Assert.Equal(PartyType.Customer, arLine.PartyType);
        Assert.Equal(customerId, arLine.PartyId);
    }

    [Fact]
    public async Task PostCompletedSaleAsync_SplitNullPayments_FallsBackToSinglePaymentMode()
    {
        var harness = CreateHarness();
        var saleId = Guid.NewGuid();

        await harness.Service.PostCompletedSaleAsync(new PostCompletedSaleRequest(
            SaleId: saleId,
            InvoiceNumber: "INV-20261228-0007",
            SaleDate: SaleDate,
            Subtotal: 200m,
            GstAmount: 24m,
            RoundOff: 0m,
            GrandTotal: 224m,
            PaymentMode: "Card",
            PostedBy: "pharm1",
            Payments: null));

        var je = harness.Db.JournalEntries.Single();
        Assert.Equal(224m, je.Lines.Single(l => l.AccountId == harness.Accounts["1020"].Id).DebitAmount);
    }

    private static Harness CreateHarness(bool isPeriodClosed = false)
    {
        var db = new FakeFinanceDbContext();
        var accounts = new Dictionary<string, ChartOfAccount>(StringComparer.OrdinalIgnoreCase)
        {
            ["1010"] = ChartOfAccount.Create("1010", "Cash in Hand", AccountType.Asset, NormalBalance.Debit, isSystemAccount: true),
            ["1020"] = ChartOfAccount.Create("1020", "Primary Bank", AccountType.Asset, NormalBalance.Debit, isSystemAccount: true),
            ["1200"] = ChartOfAccount.Create("1200", "Accounts Receivable", AccountType.Asset, NormalBalance.Debit, isSystemAccount: true),
            ["2201"] = ChartOfAccount.Create("2201", "Output CGST", AccountType.Liability, NormalBalance.Credit, isSystemAccount: true),
            ["2202"] = ChartOfAccount.Create("2202", "Output SGST", AccountType.Liability, NormalBalance.Credit, isSystemAccount: true),
            ["2203"] = ChartOfAccount.Create("2203", "Output IGST", AccountType.Liability, NormalBalance.Credit, isSystemAccount: true),
            ["4010"] = ChartOfAccount.Create("4010", "Retail Sales", AccountType.Revenue, NormalBalance.Credit, isSystemAccount: true),
            ["4020"] = ChartOfAccount.Create("4020", "Wholesale Sales", AccountType.Revenue, NormalBalance.Credit, isSystemAccount: true),
            ["6560"] = ChartOfAccount.Create("6560", "Misc / Round Off", AccountType.Expense, NormalBalance.Debit, isSystemAccount: true)
        };

        foreach (var account in accounts.Values)
            db.ChartOfAccounts.Add(account);

        var period = FinancialPeriod.Create("2026-12", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));
        if (isPeriodClosed)
            period.Close(new FixedTimeProvider(FixedNow), "admin");

        db.FinancialPeriods.Add(period);
        db.VoucherSequences.Add(VoucherSequence.Create(VoucherType.JV, "JV", "2627"));

        var time = new FixedTimeProvider(FixedNow);
        return new Harness(db, accounts, new SalePostingService(db, time));
    }

    private sealed record Harness(
        FakeFinanceDbContext Db,
        Dictionary<string, ChartOfAccount> Accounts,
        SalePostingService Service);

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
