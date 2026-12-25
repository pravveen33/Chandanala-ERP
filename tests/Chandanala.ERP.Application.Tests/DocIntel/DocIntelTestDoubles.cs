using System.Linq.Expressions;
using Chandanala.ERP.Application.DocIntel;
using Chandanala.ERP.Domain.DocIntel.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.DocIntel;

internal sealed class FakeDocIntelDbContext : IDocIntelDbContext
{
    public DbSet<DocIntelDocument> Documents { get; } = new InMemoryDbSet<DocIntelDocument>();
    public DbSet<OcrRun> OcrRuns { get; } = new InMemoryDbSet<OcrRun>();
    public DbSet<OcrTextBlock> OcrTextBlocks { get; } = new InMemoryDbSet<OcrTextBlock>();
    public DbSet<DocumentProposal> DocumentProposals { get; } = new InMemoryDbSet<DocumentProposal>();
    public DbSet<FieldCorrection> FieldCorrections { get; } = new InMemoryDbSet<FieldCorrection>();
    public DbSet<EvidenceManifest> EvidenceManifests { get; } = new InMemoryDbSet<EvidenceManifest>();

    public int SaveChangesCalls { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveChangesCalls++;
        return Task.FromResult(1);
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

internal sealed class FakeDocumentStorageService : IDocumentStorageService
{
    public int SaveCalls { get; private set; }

    public Task<StoredDocumentInfo> SaveAsync(
        Stream content,
        string originalFileName,
        string contentType,
        CancellationToken ct = default)
    {
        SaveCalls++;
        using var ms = new MemoryStream();
        content.CopyTo(ms);
        return Task.FromResult(new StoredDocumentInfo(
            StoragePath: $"docintel/{SaveCalls:D4}-{originalFileName}",
            Sha256Hash: "unused",
            FileSizeBytes: ms.Length));
    }

    public Task<Stream> OpenReadAsync(string storagePath, CancellationToken ct = default)
        => Task.FromResult<Stream>(new MemoryStream());

    public Task DeleteAsync(string storagePath, CancellationToken ct = default)
        => Task.CompletedTask;
}

internal sealed class FixedDocIntelTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}
