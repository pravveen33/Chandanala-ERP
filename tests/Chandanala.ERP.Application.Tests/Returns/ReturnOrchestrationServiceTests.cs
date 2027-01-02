using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Returns;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Domain.Procurement.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Returns;

public sealed class ReturnOrchestrationServiceTests
{
    private static readonly DateOnly ReturnDate = new(2026, 7, 15);
    private static readonly DateTimeOffset FixedUtc = new(2026, 7, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ProcessSalesReturnAsync_FullAndPartialReturns_RestoresBatchWritesStockTxAndCreatesCustomerCreditNoteWithoutGlPosting()
    {
        var (ops, proc, fin, service) = CreateHarness();
        var medicineId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var batch = Batch.Create(medicineId, "B-SR-01", new DateOnly(2027, 6, 30), 80m, 120m, 100m, 12m, 10);
        var sale = Sale.Create("INV-S-001", new DateOnly(2026, 7, 10), 1000m, 0m, 120m, 0m, 1120m, "Cash", "Asha");
        var saleItem = SaleItem.Create(sale.Id, medicineId, batch.Id, batch.BatchNumber, 10, 100m, 120m, 0m, 12m, 1120m);

        ops.Batches.Add(batch);
        ops.Sales.Add(sale);
        ops.SaleItems.Add(saleItem);

        // Partial return of 4 units
        var res1 = await service.ProcessSalesReturnAsync(new ProcessSalesReturnRequest(
            "SR-001",
            sale.Id,
            customerId,
            ReturnDate,
            "Partial customer return",
            "manager-1",
            FixedUtc,
            NoteDocumentCategory.GstStatutory,
            [new SalesReturnLineInput(medicineId, batch.Id, batch.BatchNumber, 4m, 100m, 48m, 448m)]));

        Assert.Equal(14, batch.QuantityAvailable);
        Assert.Single(res1.StockTransactionIds);

        // Second partial return of remaining 6 units
        var res2 = await service.ProcessSalesReturnAsync(new ProcessSalesReturnRequest(
            "SR-002",
            sale.Id,
            customerId,
            ReturnDate,
            "Remaining customer return",
            "manager-1",
            FixedUtc.AddMinutes(5),
            NoteDocumentCategory.GstStatutory,
            [new SalesReturnLineInput(medicineId, batch.Id, batch.BatchNumber, 6m, 100m, 72m, 672m)]));

        Assert.Equal(20, batch.QuantityAvailable);
        Assert.Equal(2, fin.CreditNotes.Count());
        Assert.All(fin.CreditNotes, cn =>
        {
            Assert.Equal(customerId, cn.CustomerId);
            Assert.Null(cn.SupplierId);
            Assert.Equal(NoteWorkflowStatus.Approved, cn.Status);
            Assert.Null(cn.LinkedJournalEntryId);
        });
        Assert.Empty(fin.JournalEntries);
        Assert.Equal(2, ops.StockTransactions.Count());
        Assert.Equal("SR-002", res2.ReturnNumber);
    }

    [Fact]
    public async Task ProcessPurchaseReturnAsync_PartialReturn_DeductsBatchWritesStockTxAndCreatesSupplierCreditNoteWithoutGlPosting()
    {
        var (ops, proc, fin, service) = CreateHarness();
        var medicineId = Guid.NewGuid();
        var supplierId = Guid.NewGuid();
        var batch = Batch.Create(medicineId, "B-PR-01", new DateOnly(2027, 6, 30), 80m, 120m, 100m, 12m, 10);
        var purchase = Purchase.Create("PUR-001", supplierId, "PINV-001", new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 1), 800m, 0m, 96m, 0m, 0m, 896m);
        var purchaseItem = PurchaseItem.Create(purchase.Id, medicineId, batch.BatchNumber, null, new DateOnly(2027, 6, 30), 80m, 120m, 100m, 12m, 10, 0, 0m, 896m);

        ops.Batches.Add(batch);
        proc.Purchases.Add(purchase);
        proc.PurchaseItems.Add(purchaseItem);

        var res = await service.ProcessPurchaseReturnAsync(new ProcessPurchaseReturnRequest(
            "PR-001",
            purchase.Id,
            ReturnDate,
            "Near-expiry return to supplier",
            "manager-1",
            FixedUtc,
            NoteDocumentCategory.GstStatutory,
            [new PurchaseReturnLineInput(medicineId, batch.Id, batch.BatchNumber, 6m, 80m, 57.60m, 537.60m)]));

        Assert.Equal(4, batch.QuantityAvailable);
        Assert.Single(res.StockTransactionIds);

        var tx = Assert.Single(ops.StockTransactions);
        Assert.Equal(StockTransactionType.ReturnOut, tx.TransactionType);
        Assert.Equal(-6, tx.QuantityChange);

        var cn = Assert.Single(fin.CreditNotes);
        Assert.Equal(supplierId, cn.SupplierId);
        Assert.Null(cn.CustomerId);
        Assert.Equal(CreditNoteType.PurchaseReturn, cn.CreditNoteType);
        Assert.Equal(NoteWorkflowStatus.Approved, cn.Status);
        Assert.Empty(fin.DebitNotes);
        Assert.Empty(fin.JournalEntries);
    }

    [Fact]
    public async Task ProcessReturns_RejectsOverReturnDuplicateAndMissingOrAutomatedApprover()
    {
        var (ops, proc, fin, service) = CreateHarness();
        var medicineId = Guid.NewGuid();
        var supplierId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var batch = Batch.Create(medicineId, "B-ERR-01", new DateOnly(2027, 6, 30), 80m, 120m, 100m, 12m, 3);
        var sale = Sale.Create("INV-ERR", new DateOnly(2026, 7, 10), 500m, 0m, 60m, 0m, 560m, "Cash", "Asha");
        var saleItem = SaleItem.Create(sale.Id, medicineId, batch.Id, batch.BatchNumber, 5, 100m, 120m, 0m, 12m, 560m);
        var purchase = Purchase.Create("PUR-ERR", supplierId, "PINV-ERR", new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 1), 400m, 0m, 48m, 0m, 0m, 448m);
        var purchaseItem = PurchaseItem.Create(purchase.Id, medicineId, batch.BatchNumber, null, new DateOnly(2027, 6, 30), 80m, 120m, 100m, 12m, 5, 0, 0m, 448m);

        ops.Batches.Add(batch);
        ops.Sales.Add(sale);
        ops.SaleItems.Add(saleItem);
        proc.Purchases.Add(purchase);
        proc.PurchaseItems.Add(purchaseItem);

        // Over-return on SalesReturn (6 > 5)
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ProcessSalesReturnAsync(
            new ProcessSalesReturnRequest("SR-OVER", sale.Id, customerId, ReturnDate, "over", "mgr", FixedUtc, NoteDocumentCategory.InternalCommercial,
                [new SalesReturnLineInput(medicineId, batch.Id, batch.BatchNumber, 6m, 100m, 0m, 600m)])));

        // Negative stock on PurchaseReturn (4 > available 3)
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ProcessPurchaseReturnAsync(
            new ProcessPurchaseReturnRequest("PR-NEG", purchase.Id, ReturnDate, "neg", "mgr", FixedUtc, NoteDocumentCategory.InternalCommercial,
                [new PurchaseReturnLineInput(medicineId, batch.Id, batch.BatchNumber, 4m, 80m, 0m, 320m)])));

        // Missing or automated approver
        await Assert.ThrowsAsync<ArgumentException>(() => service.ProcessSalesReturnAsync(
            new ProcessSalesReturnRequest("SR-NOAPP", sale.Id, customerId, ReturnDate, "noapp", "", FixedUtc, NoteDocumentCategory.InternalCommercial,
                [new SalesReturnLineInput(medicineId, batch.Id, batch.BatchNumber, 1m, 100m, 0m, 100m)])));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ProcessSalesReturnAsync(
            new ProcessSalesReturnRequest("SR-AI", sale.Id, customerId, ReturnDate, "ai", "AI", FixedUtc, NoteDocumentCategory.InternalCommercial,
                [new SalesReturnLineInput(medicineId, batch.Id, batch.BatchNumber, 1m, 100m, 0m, 100m)])));

        // Valid once, then duplicate return number rejected
        await service.ProcessSalesReturnAsync(
            new ProcessSalesReturnRequest("SR-DUP", sale.Id, customerId, ReturnDate, "ok", "mgr", FixedUtc, NoteDocumentCategory.InternalCommercial,
                [new SalesReturnLineInput(medicineId, batch.Id, batch.BatchNumber, 1m, 100m, 0m, 100m)]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ProcessSalesReturnAsync(
            new ProcessSalesReturnRequest("SR-DUP", sale.Id, customerId, ReturnDate, "dup", "mgr", FixedUtc, NoteDocumentCategory.InternalCommercial,
                [new SalesReturnLineInput(medicineId, batch.Id, batch.BatchNumber, 1m, 100m, 0m, 100m)])));

        Assert.Single(fin.CreditNotes);
    }

    private static (
        FakeOperationsDbContext Ops,
        FakeProcurementDbContext Proc,
        FakeFinanceDbContext Fin,
        ReturnOrchestrationService Service) CreateHarness()
    {
        var ops = new FakeOperationsDbContext();
        var proc = new FakeProcurementDbContext();
        var fin = new FakeFinanceDbContext();
        return (ops, proc, fin, new ReturnOrchestrationService(ops, proc, fin));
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

    private sealed class FakeProcurementDbContext : IProcurementDbContext
    {
        public DbSet<Supplier> Suppliers { get; } = new InMemoryDbSet<Supplier>();
        public DbSet<SupplierHistory> SupplierHistories { get; } = new InMemoryDbSet<SupplierHistory>();
        public DbSet<SupplierChangeRequest> SupplierChangeRequests { get; } = new InMemoryDbSet<SupplierChangeRequest>();
        public DbSet<Purchase> Purchases { get; } = new InMemoryDbSet<Purchase>();
        public DbSet<PurchaseItem> PurchaseItems { get; } = new InMemoryDbSet<PurchaseItem>();
        public DbSet<PurchaseReturn> PurchaseReturns { get; } = new InMemoryDbSet<PurchaseReturn>();
        public DbSet<PurchaseReturnItem> PurchaseReturnItems { get; } = new InMemoryDbSet<PurchaseReturnItem>();
        public void SetOriginalRowVersion(Supplier entity, uint rowVersion) { }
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

        public override IEntityType EntityType => null!;

        public override EntityEntry<TEntity> Add(TEntity entity)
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
        public IQueryable CreateQuery(Expression expression) => new TestAsyncEnumerable<TEntity>(expression);
        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new TestAsyncEnumerable<TElement>(expression);
        public object? Execute(Expression expression) => inner.Execute(expression);
        public TResult Execute<TResult>(Expression expression) => inner.Execute<TResult>(expression);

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
        public TestAsyncEnumerable(Expression expression) : base(expression) { }
        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
            => new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
        IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);
    }

    private sealed class TestAsyncEnumerator<T>(IEnumerator<T> inner) : IAsyncEnumerator<T>
    {
        public T Current => inner.Current;
        public ValueTask DisposeAsync() { inner.Dispose(); return ValueTask.CompletedTask; }
        public ValueTask<bool> MoveNextAsync() => ValueTask.FromResult(inner.MoveNext());
    }
}
