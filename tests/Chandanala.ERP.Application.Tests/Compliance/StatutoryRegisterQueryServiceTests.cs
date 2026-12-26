using System.Linq.Expressions;
using Chandanala.ERP.Application.Compliance;
using Chandanala.ERP.Application.Compliance.Registers;
using Chandanala.ERP.Domain.Compliance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Compliance;

public sealed class StatutoryRegisterQueryServiceTests
{
    [Fact]
    public async Task GetScheduleH1EntriesAsync_FiltersByDateAndSearchTerm_AndOrdersNewestFirst()
    {
        var db = new FakeComplianceDbContext();
        var older = ScheduleH1RegisterEntry.Create(
            "H1-20260701-AAA", new DateTimeOffset(2026, 7, 1, 9, 0, 0, TimeSpan.Zero),
            Guid.NewGuid(), "INV-001", Guid.NewGuid(), "RX-001", "Asha Devi", "Dr. Sen",
            Guid.NewGuid(), "Azithromycin 500mg", Guid.NewGuid(), "B-01", 5m, Guid.NewGuid(), "Pharm A");
        var newer = ScheduleH1RegisterEntry.Create(
            "H1-20260710-BBB", new DateTimeOffset(2026, 7, 10, 14, 0, 0, TimeSpan.Zero),
            Guid.NewGuid(), "INV-002", Guid.NewGuid(), "RX-002", "Asha Devi", "Dr. Das",
            Guid.NewGuid(), "Cefixime 200mg", Guid.NewGuid(), "B-02", 10m, Guid.NewGuid(), "Pharm B");
        var outOfRange = ScheduleH1RegisterEntry.Create(
            "H1-20260615-CCC", new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero),
            Guid.NewGuid(), "INV-003", Guid.NewGuid(), "RX-003", "Asha Devi", "Dr. Roy",
            Guid.NewGuid(), "Azithromycin 500mg", Guid.NewGuid(), "B-03", 4m, Guid.NewGuid(), "Pharm C");

        db.ScheduleH1RegisterEntries.Add(older);
        db.ScheduleH1RegisterEntries.Add(newer);
        db.ScheduleH1RegisterEntries.Add(outOfRange);

        var service = new StatutoryRegisterQueryService(db);

        var byDate = await service.GetScheduleH1EntriesAsync(
            new StatutoryRegisterFilter(new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 15)));

        Assert.Equal(2, byDate.Count);
        Assert.Equal("H1-20260710-BBB", byDate[0].EntryNumber);
        Assert.Equal("H1-20260701-AAA", byDate[1].EntryNumber);

        var bySearch = await service.GetScheduleH1EntriesAsync(
            new StatutoryRegisterFilter(new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 15), "cefixime"));

        var single = Assert.Single(bySearch);
        Assert.Equal("H1-20260710-BBB", single.EntryNumber);
    }

    [Fact]
    public async Task GetScheduleXEntriesAsync_FiltersByDateAndSearchTerm_AndOrdersNewestFirst()
    {
        var db = new FakeComplianceDbContext();
        var older = ScheduleXRecordEntry.Create(
            "X-20260702-AAA", new DateTimeOffset(2026, 7, 2, 8, 0, 0, TimeSpan.Zero),
            Guid.NewGuid(), "INV-X01", Guid.NewGuid(), "RX-X01", "Ramesh", "Dr. Rao",
            Guid.NewGuid(), "Alprazolam 0.5mg", Guid.NewGuid(), "BX-1", 10m, "copy://x1.pdf", Guid.NewGuid(), "Pharm A");
        var newer = ScheduleXRecordEntry.Create(
            "X-20260712-BBB", new DateTimeOffset(2026, 7, 12, 16, 0, 0, TimeSpan.Zero),
            Guid.NewGuid(), "INV-X02", Guid.NewGuid(), "RX-X02", "Sita", "Dr. Rao",
            Guid.NewGuid(), "Zolpidem 10mg", Guid.NewGuid(), "BX-2", 6m, "copy://x2.pdf", Guid.NewGuid(), "Pharm B");

        db.ScheduleXRecordEntries.Add(older);
        db.ScheduleXRecordEntries.Add(newer);

        var service = new StatutoryRegisterQueryService(db);

        var all = await service.GetScheduleXEntriesAsync(
            new StatutoryRegisterFilter(new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 31)));

        Assert.Equal(2, all.Count);
        Assert.Equal("X-20260712-BBB", all[0].EntryNumber);
        Assert.Equal("X-20260702-AAA", all[1].EntryNumber);

        var filtered = await service.GetScheduleXEntriesAsync(
            new StatutoryRegisterFilter(SearchTerm: "SITA"));
        var match = Assert.Single(filtered);
        Assert.Equal("X-20260712-BBB", match.EntryNumber);
    }

    [Fact]
    public void ExportCsv_QuotesCommasAndQuotes_AndNeutralizesFormulaInjection()
    {
        var db = new FakeComplianceDbContext();
        var service = new StatutoryRegisterQueryService(db);

        var h1Row = new ScheduleH1RegisterRow(
            Guid.NewGuid(),
            "H1-20260715-001",
            new DateTimeOffset(2026, 7, 15, 10, 0, 0, TimeSpan.Zero),
            Guid.NewGuid(),
            "INV-001",
            Guid.NewGuid(),
            "RX-001",
            "=CMD(\"calc\")",
            "12, MG \"Main\" Road",
            "+Dr. Sen",
            "-REG123",
            Guid.NewGuid(),
            "@Med, Tab",
            Guid.NewGuid(),
            "B-1",
            5m,
            Guid.NewGuid(),
            "\tPharm",
            new DateOnly(2029, 7, 15));

        var h1Csv = service.ExportScheduleH1Csv([h1Row]);
        var h1Lines = h1Csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, h1Lines.Length);
        Assert.StartsWith("EntryNumber,RecordedAtUtc,InvoiceNumber", h1Lines[0]);
        Assert.Contains("\"'=CMD(\"\"calc\"\")\"", h1Lines[1]);
        Assert.Contains("\"12, MG \"\"Main\"\" Road\"", h1Lines[1]);
        Assert.Contains("'+Dr. Sen", h1Lines[1]);
        Assert.Contains("'-REG123", h1Lines[1]);
        Assert.Contains("\"'@Med, Tab\"", h1Lines[1]);
        Assert.Contains("'\tPharm", h1Lines[1]);

        var xRow = new ScheduleXRecordRow(
            Guid.NewGuid(),
            "X-20260715-001",
            new DateTimeOffset(2026, 7, 15, 10, 0, 0, TimeSpan.Zero),
            Guid.NewGuid(),
            "INV-X1",
            Guid.NewGuid(),
            "RX-X1",
            "Ramesh",
            null,
            "Dr. Das",
            null,
            Guid.NewGuid(),
            "Alprazolam",
            Guid.NewGuid(),
            "BX-1",
            10m,
            "=HYPERLINK(\"http://bad\")",
            null,
            Guid.NewGuid(),
            "Pharm X",
            new DateOnly(2028, 7, 15));

        var xCsv = service.ExportScheduleXCsv([xRow]);
        Assert.Contains("DuplicateCopyReference", xCsv);
        Assert.Contains("\"'=HYPERLINK(\"\"http://bad\"\")\"", xCsv);
    }

    private sealed class FakeComplianceDbContext : IComplianceDbContext
    {
        public DbSet<RegulatoryRuleMaster> RegulatoryRules { get; } = new TestDbSet<RegulatoryRuleMaster>();
        public DbSet<Prescription> Prescriptions { get; } = new TestDbSet<Prescription>();
        public DbSet<PrescriptionLine> PrescriptionLines { get; } = new TestDbSet<PrescriptionLine>();
        public DbSet<ComplianceAuditEvent> ComplianceAuditEvents { get; } = new TestDbSet<ComplianceAuditEvent>();
        public DbSet<ScheduleH1RegisterEntry> ScheduleH1RegisterEntries { get; } = new TestDbSet<ScheduleH1RegisterEntry>();
        public DbSet<ScheduleXRecordEntry> ScheduleXRecordEntries { get; } = new TestDbSet<ScheduleXRecordEntry>();

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }

    private sealed class TestDbSet<TEntity> : DbSet<TEntity>, IQueryable<TEntity>, IAsyncEnumerable<TEntity>
        where TEntity : class
    {
        private readonly List<TEntity> _data = [];
        private readonly IQueryable<TEntity> _queryable;

        public TestDbSet()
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
