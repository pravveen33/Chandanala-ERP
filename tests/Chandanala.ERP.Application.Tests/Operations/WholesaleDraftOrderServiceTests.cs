using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Finance.Services;
using Chandanala.ERP.Application.Operations.Sales;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Operations;

public sealed class WholesaleDraftOrderServiceTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Fact]
    public async Task SaveDraftAsync_DoesNotDeductStockOrPostJournalEntry()
    {
        var harness = CreateHarness(initialStock: 50);

        var draftId = await harness.Service.SaveDraftAsync(new SaveDraftOrderRequest(
            DraftNumber: "DRF-20261228-0001",
            OrderDate: Today,
            Subtotal: 1000m,
            DiscountAmount: 0m,
            GstAmount: 120m,
            RoundOff: 0m,
            GrandTotal: 1120m,
            PaymentMode: "Credit",
            CustomerName: "ABC Pharma",
            CustomerPhone: "9876543210",
            DoctorName: null,
            Remarks: "Wholesale quote",
            Lines:
            [
                new DraftOrderLineInput(
                    harness.Batch.MedicineId, harness.Batch.Id, harness.Batch.BatchNumber,
                    Quantity: 10, UnitPrice: 100m, Mrp: 120m, DiscountPercentage: 0m, GstPercentage: 12m, LineTotal: 1120m,
                    CostRateSnapshot: 80m, SoldUnitLabel: "Strip", ConversionFactor: 1m)
            ]));

        var saved = harness.OpsDb.Sales.Single(s => s.Id == draftId);
        Assert.Equal(SaleStatus.Draft, saved.Status);
        Assert.Equal(50, harness.Batch.QuantityAvailable);
        Assert.Empty(harness.OpsDb.StockTransactions);
        Assert.Empty(harness.FinanceDb.JournalEntries);
    }

    [Fact]
    public async Task ConvertDraftToSaleAsync_DeductsStockOnceAndPostsBalancedJournalEntry()
    {
        var harness = CreateHarness(initialStock: 50);
        var customerId = Guid.NewGuid();

        var draftId = await harness.Service.SaveDraftAsync(new SaveDraftOrderRequest(
            DraftNumber: "DRF-20261228-0002",
            OrderDate: Today,
            Subtotal: 1000m,
            DiscountAmount: 0m,
            GstAmount: 120m,
            RoundOff: 0m,
            GrandTotal: 1120m,
            PaymentMode: "Credit",
            CustomerName: "ABC Pharma",
            CustomerPhone: "9876543210",
            DoctorName: null,
            Remarks: null,
            Lines:
            [
                new DraftOrderLineInput(
                    harness.Batch.MedicineId, harness.Batch.Id, harness.Batch.BatchNumber,
                    Quantity: 10, UnitPrice: 100m, Mrp: 120m, DiscountPercentage: 0m, GstPercentage: 12m, LineTotal: 1120m)
            ]));

        var result = await harness.Service.ConvertDraftToSaleAsync(new ConvertDraftToSaleRequest(
            DraftSaleId: draftId,
            InvoiceNumber: "INV-20261228-0001",
            PostedBy: "pharm1",
            AsOfDate: Today,
            CustomerId: customerId,
            CreditLimit: 5000m,
            CurrentOutstanding: 1000m,
            IsWholesale: true));

        var converted = harness.OpsDb.Sales.Single(s => s.Id == draftId);
        Assert.Equal(SaleStatus.Completed, converted.Status);
        Assert.Equal("INV-20261228-0001", converted.InvoiceNumber);
        Assert.Equal(40, harness.Batch.QuantityAvailable);
        Assert.Single(harness.OpsDb.StockTransactions);
        Assert.Single(harness.FinanceDb.JournalEntries);

        var je = harness.FinanceDb.JournalEntries.Single();
        Assert.Equal(result.JournalEntryId, je.Id);
        Assert.Equal(je.Lines.Sum(l => l.DebitAmount), je.Lines.Sum(l => l.CreditAmount));
    }

    [Fact]
    public async Task ConvertDraftToSaleAsync_CreditLimitExceeded_BlocksWithoutStockOrGlChange()
    {
        var harness = CreateHarness(initialStock: 50);

        var draftId = await harness.Service.SaveDraftAsync(new SaveDraftOrderRequest(
            DraftNumber: "DRF-20261228-0003",
            OrderDate: Today,
            Subtotal: 1000m,
            DiscountAmount: 0m,
            GstAmount: 120m,
            RoundOff: 0m,
            GrandTotal: 1120m,
            PaymentMode: "Credit",
            CustomerName: "ABC Pharma",
            CustomerPhone: "9876543210",
            DoctorName: null,
            Remarks: null,
            Lines:
            [
                new DraftOrderLineInput(
                    harness.Batch.MedicineId, harness.Batch.Id, harness.Batch.BatchNumber,
                    Quantity: 10, UnitPrice: 100m, Mrp: 120m, DiscountPercentage: 0m, GstPercentage: 12m, LineTotal: 1120m)
            ]));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            harness.Service.ConvertDraftToSaleAsync(new ConvertDraftToSaleRequest(
                DraftSaleId: draftId,
                InvoiceNumber: "INV-20261228-0002",
                PostedBy: "pharm1",
                AsOfDate: Today,
                CustomerId: Guid.NewGuid(),
                CreditLimit: 2000m,
                CurrentOutstanding: 1500m,
                IsWholesale: true)));

        Assert.Equal(SaleStatus.Draft, harness.OpsDb.Sales.Single().Status);
        Assert.Equal(50, harness.Batch.QuantityAvailable);
        Assert.Empty(harness.OpsDb.StockTransactions);
        Assert.Empty(harness.FinanceDb.JournalEntries);
    }

    private static Harness CreateHarness(int initialStock)
    {
        var opsDb = new FakeOperationsDbContext();
        var financeDb = new FakeFinanceDbContext();

        var batch = Batch.Create(Guid.NewGuid(), "B-W1", Today.AddMonths(12), 80m, 120m, 100m, 12m, initialStock);
        opsDb.Batches.Add(batch);

        financeDb.ChartOfAccounts.AddRange(
            ChartOfAccount.Create("1010", "Cash in Hand", AccountType.Asset, NormalBalance.Debit, isSystemAccount: true),
            ChartOfAccount.Create("1020", "Primary Bank Account", AccountType.Asset, NormalBalance.Debit, isSystemAccount: true),
            ChartOfAccount.Create("1200", "Accounts Receivable", AccountType.Asset, NormalBalance.Debit, isSystemAccount: true),
            ChartOfAccount.Create("2201", "Output CGST", AccountType.Liability, NormalBalance.Credit, isSystemAccount: true),
            ChartOfAccount.Create("2202", "Output SGST", AccountType.Liability, NormalBalance.Credit, isSystemAccount: true),
            ChartOfAccount.Create("2203", "Output IGST", AccountType.Liability, NormalBalance.Credit, isSystemAccount: true),
            ChartOfAccount.Create("4010", "Retail Sales", AccountType.Revenue, NormalBalance.Credit, isSystemAccount: true),
            ChartOfAccount.Create("4020", "Wholesale Sales", AccountType.Revenue, NormalBalance.Credit, isSystemAccount: true),
            ChartOfAccount.Create("6560", "Misc / Round Off", AccountType.Expense, NormalBalance.Debit, isSystemAccount: true));

        financeDb.FinancialPeriods.Add(FinancialPeriod.Create("FY26-27", new DateOnly(2026, 4, 1), new DateOnly(2027, 3, 31)));
        financeDb.VoucherSequences.Add(VoucherSequence.Create(VoucherType.JV, "JV", "2627"));

        var salePosting = new SalePostingService(financeDb, new FixedTimeProvider(FixedNow));
        var service = new WholesaleDraftOrderService(opsDb, salePosting);
        return new Harness(opsDb, financeDb, batch, service);
    }

    private sealed record Harness(
        FakeOperationsDbContext OpsDb,
        FakeFinanceDbContext FinanceDb,
        Batch Batch,
        WholesaleDraftOrderService Service);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeOperationsDbContext : IOperationsDbContext
    {
        public DbSet<Batch> Batches { get; } = new InMemoryDbSet<Batch>();
        public DbSet<StockTransaction> StockTransactions { get; } = new InMemoryDbSet<StockTransaction>();
        public DbSet<Sale> Sales { get; } = new InMemoryDbSet<Sale>();
        public DbSet<SaleItem> SaleItems { get; } = new InMemoryDbSet<SaleItem>();
        public DbSet<StockAdjustment> StockAdjustments { get; } = new InMemoryDbSet<StockAdjustment>();
        public DbSet<InvoiceSequence> InvoiceSequences { get; } = new InMemoryDbSet<InvoiceSequence>();
        public DbSet<SalesReturn> SalesReturns { get; } = new InMemoryDbSet<SalesReturn>();
        public DbSet<SalesReturnItem> SalesReturnItems { get; } = new InMemoryDbSet<SalesReturnItem>();
        public DbSet<SalePayment> SalePayments { get; } = new InMemoryDbSet<SalePayment>();
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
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
