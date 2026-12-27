using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Abstractions.Security;
using Chandanala.ERP.Application.Operations.StockAdjustments;
using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Operations;

public sealed class StockAdjustmentServiceTests
{
    private static readonly DateOnly AdjDate = new(2026, 7, 15);
    private static readonly DateTimeOffset FixedUtc = new(2026, 7, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExecuteAsync_ApprovedExpiryAdjustment_DeductsBatchCreatesStockTransactionAndLinksId()
    {
        var db = new FakeOperationsDbContext();
        var medicineId = Guid.NewGuid();
        var batch = Batch.Create(medicineId, "B-EXP-01", new DateOnly(2026, 6, 30), 10m, 15m, 14m, 12m, 50);
        var adjustment = StockAdjustment.Create(
            "ADJ-2026-0001",
            batch.Id,
            medicineId,
            batch.BatchNumber,
            AdjDate,
            StockAdjustmentReason.Expiry,
            StockAdjustmentDirection.Out,
            12m,
            "Expired stock write-off");
        adjustment.SubmitForApproval();
        adjustment.Approve("inv-manager", FixedUtc);

        db.Batches.Add(batch);
        db.StockAdjustments.Add(adjustment);

        var service = new StockAdjustmentService(db, new FakeCurrentUser("op-1", "warehouse-op"));
        var result = await service.ExecuteAsync(new ExecuteStockAdjustmentRequest(adjustment.Id, "warehouse-op"));

        Assert.Equal(38, batch.QuantityAvailable);
        Assert.Equal(38, result.BalanceAfter);
        Assert.Equal(12, result.QuantityUnits);
        Assert.Equal(result.StockTransactionId, adjustment.LinkedStockTransactionId);

        var tx = Assert.Single(db.StockTransactions);
        Assert.Equal(StockTransactionType.AdjustmentOut, tx.TransactionType);
        Assert.Equal(-12, tx.QuantityChange);
        Assert.Equal(38, tx.BalanceAfter);
        Assert.Equal(nameof(StockAdjustment), tx.ReferenceType);
        Assert.Equal(adjustment.Id, tx.ReferenceId);
        Assert.Equal("ADJ-2026-0001", tx.ReferenceNumber);
    }

    [Theory]
    [InlineData(StockAdjustmentStatus.Draft)]
    [InlineData(StockAdjustmentStatus.PendingApproval)]
    [InlineData(StockAdjustmentStatus.Cancelled)]
    public async Task ExecuteAsync_WhenNotApproved_ThrowsAndWritesNothing(StockAdjustmentStatus status)
    {
        var db = new FakeOperationsDbContext();
        var medicineId = Guid.NewGuid();
        var batch = Batch.Create(medicineId, "B-02", new DateOnly(2027, 1, 1), 10m, 15m, 14m, 12m, 20);
        var adjustment = StockAdjustment.Create(
            "ADJ-2026-0002", batch.Id, medicineId, batch.BatchNumber, AdjDate,
            StockAdjustmentReason.Breakage, StockAdjustmentDirection.Out, 5m);

        if (status == StockAdjustmentStatus.PendingApproval)
            adjustment.SubmitForApproval();
        else if (status == StockAdjustmentStatus.Cancelled)
            adjustment.Cancel();

        db.Batches.Add(batch);
        db.StockAdjustments.Add(adjustment);

        var service = new StockAdjustmentService(db, new FakeCurrentUser("op-1", "warehouse-op"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(new ExecuteStockAdjustmentRequest(adjustment.Id, "warehouse-op")));

        Assert.Equal(20, batch.QuantityAvailable);
        Assert.Empty(db.StockTransactions);
    }

    [Fact]
    public async Task ExecuteAsync_WhenAlreadyExecutedOrSameApprover_ThrowsAndWritesNothing()
    {
        var db = new FakeOperationsDbContext();
        var medicineId = Guid.NewGuid();
        var batch = Batch.Create(medicineId, "B-03", new DateOnly(2027, 1, 1), 10m, 15m, 14m, 12m, 20);

        var alreadyExecuted = StockAdjustment.Create(
            "ADJ-2026-0003", batch.Id, medicineId, batch.BatchNumber, AdjDate,
            StockAdjustmentReason.Breakage, StockAdjustmentDirection.Out, 2m);
        alreadyExecuted.SubmitForApproval();
        alreadyExecuted.Approve("Alice", FixedUtc);
        alreadyExecuted.LinkStockTransaction(Guid.NewGuid());

        var sameActor = StockAdjustment.Create(
            "ADJ-2026-0004", batch.Id, medicineId, batch.BatchNumber, AdjDate,
            StockAdjustmentReason.Damage, StockAdjustmentDirection.Out, 2m);
        sameActor.SubmitForApproval();
        sameActor.Approve("Alice", FixedUtc);

        db.Batches.Add(batch);
        db.StockAdjustments.Add(alreadyExecuted);
        db.StockAdjustments.Add(sameActor);

        var service = new StockAdjustmentService(db, new FakeCurrentUser("alice-id", "alice"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(new ExecuteStockAdjustmentRequest(alreadyExecuted.Id, "bob")));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(new ExecuteStockAdjustmentRequest(sameActor.Id, "alice")));

        Assert.Equal(20, batch.QuantityAvailable);
        Assert.Empty(db.StockTransactions);
    }

    [Fact]
    public async Task ExecuteAsync_WhenOutboundExceedsAvailableStock_ThrowsAndPreventsNegativeStock()
    {
        var db = new FakeOperationsDbContext();
        var medicineId = Guid.NewGuid();
        var batch = Batch.Create(medicineId, "B-04", new DateOnly(2027, 1, 1), 10m, 15m, 14m, 12m, 5);
        var adjustment = StockAdjustment.Create(
            "ADJ-2026-0005", batch.Id, medicineId, batch.BatchNumber, AdjDate,
            StockAdjustmentReason.Expiry, StockAdjustmentDirection.Out, 8m);
        adjustment.SubmitForApproval();
        adjustment.Approve("inv-manager", FixedUtc);

        db.Batches.Add(batch);
        db.StockAdjustments.Add(adjustment);

        var service = new StockAdjustmentService(db, new FakeCurrentUser("op-1", "warehouse-op"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(new ExecuteStockAdjustmentRequest(adjustment.Id, "warehouse-op")));

        Assert.Equal(5, batch.QuantityAvailable);
        Assert.Null(adjustment.LinkedStockTransactionId);
        Assert.Empty(db.StockTransactions);
    }

    [Fact]
    public async Task ExecuteAsync_WhenUnauthenticated_ThrowsUnauthorizedAccessException()
    {
        var db = new FakeOperationsDbContext();
        var service = new StockAdjustmentService(db, FakeCurrentUser.Anonymous);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.ExecuteAsync(new ExecuteStockAdjustmentRequest(Guid.NewGuid(), "spoofed-op")));
    }

    private sealed class FakeCurrentUser(string? userId, string? userName, bool isAuthenticated = true) : ICurrentUserService
    {
        public static FakeCurrentUser Anonymous => new(null, null, isAuthenticated: false);
        public string? UserId => userId;
        public string? UserName => userName;
        public IReadOnlyCollection<string> Roles => Array.Empty<string>();
        public bool IsAuthenticated => isAuthenticated;
        public bool HasRole(string role) => false;
    }

    private sealed class FakeOperationsDbContext : IOperationsDbContext
    {
        public DbSet<Batch> Batches { get; } = new InMemoryDbSet<Batch>();
        public DbSet<StockTransaction> StockTransactions { get; } = new InMemoryDbSet<StockTransaction>();
        public DbSet<Sale> Sales { get; } = new InMemoryDbSet<Sale>();
        public DbSet<SaleItem> SaleItems { get; } = new InMemoryDbSet<SaleItem>();
        public DbSet<StockAdjustment> StockAdjustments { get; } = new InMemoryDbSet<StockAdjustment>();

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
        public TestAsyncEnumerable(Expression expression) : base(expression)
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
