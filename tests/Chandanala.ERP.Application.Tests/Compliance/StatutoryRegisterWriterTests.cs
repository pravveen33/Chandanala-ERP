using System.Linq.Expressions;
using Chandanala.ERP.Application.Compliance;
using Chandanala.ERP.Application.Compliance.Registers;
using Chandanala.ERP.Domain.Compliance.Entities;
using Chandanala.ERP.Domain.Compliance.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Compliance;

public sealed class StatutoryRegisterWriterTests
{
    private static readonly DateTimeOffset FixedDispensedAt = new(2026, 7, 15, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RecordDispenseAsync_ScheduleH1_WritesRegisterEntryWithThreeYearRetentionAndAuditEvent()
    {
        var db = new FakeComplianceDbContext();
        var writer = new StatutoryRegisterWriter(db);

        var result = await writer.RecordDispenseAsync(CreateRequest(
            scheduleType: RegulatoryScheduleType.ScheduleH1,
            controlledSubstanceType: ControlledSubstanceType.None));

        Assert.Equal(1, result.RecordedCount);
        Assert.NotNull(result.ScheduleH1EntryId);
        Assert.Null(result.ScheduleXEntryId);
        Assert.NotNull(result.AuditEventId);
        Assert.Equal(1, db.SaveChangesCallCount);

        var h1Entry = await db.ScheduleH1RegisterEntries.SingleAsync();
        Assert.Equal(result.ScheduleH1EntryId, h1Entry.Id);
        Assert.StartsWith("H1-20260715-", h1Entry.EntryNumber);
        Assert.Equal(new DateOnly(2029, 7, 15), h1Entry.RetentionUntilDate);

        var auditEvent = await db.ComplianceAuditEvents.SingleAsync();
        Assert.Equal(result.AuditEventId, auditEvent.Id);
        Assert.Equal("ScheduleH1DispenseRecorded", auditEvent.Action);
    }

    [Fact]
    public async Task RecordDispenseAsync_ScheduleX_WritesRecordEntryWithTwoYearRetentionAndAuditEvent()
    {
        var db = new FakeComplianceDbContext();
        var writer = new StatutoryRegisterWriter(db);

        var result = await writer.RecordDispenseAsync(CreateRequest(
            scheduleType: RegulatoryScheduleType.ScheduleX,
            controlledSubstanceType: ControlledSubstanceType.None,
            duplicateCopyReference: "docintel://rx-copies/rx-001.pdf",
            duplicateCopySha256: "abc123"));

        Assert.Equal(1, result.RecordedCount);
        Assert.Null(result.ScheduleH1EntryId);
        Assert.NotNull(result.ScheduleXEntryId);
        Assert.NotNull(result.AuditEventId);
        Assert.Equal(1, db.SaveChangesCallCount);

        var xEntry = await db.ScheduleXRecordEntries.SingleAsync();
        Assert.Equal(result.ScheduleXEntryId, xEntry.Id);
        Assert.StartsWith("X-20260715-", xEntry.EntryNumber);
        Assert.Equal(new DateOnly(2028, 7, 15), xEntry.RetentionUntilDate);
        Assert.Equal("docintel://rx-copies/rx-001.pdf", xEntry.DuplicateCopyReference);

        var auditEvent = await db.ComplianceAuditEvents.SingleAsync();
        Assert.Equal(result.AuditEventId, auditEvent.Id);
        Assert.Equal("ScheduleXDispenseRecorded", auditEvent.Action);
    }

    [Fact]
    public async Task RecordDispenseAsync_ScheduleXWithoutDuplicateCopyReference_ThrowsAndPersistsNothing()
    {
        var db = new FakeComplianceDbContext();
        var writer = new StatutoryRegisterWriter(db);

        await Assert.ThrowsAsync<ArgumentException>(() => writer.RecordDispenseAsync(CreateRequest(
            scheduleType: RegulatoryScheduleType.ScheduleX,
            controlledSubstanceType: ControlledSubstanceType.None,
            duplicateCopyReference: null)));

        Assert.Empty(db.ScheduleXRecordEntries);
        Assert.Empty(db.ComplianceAuditEvents);
        Assert.Equal(0, db.SaveChangesCallCount);
    }

    [Fact]
    public async Task RecordDispenseAsync_NdpsControlledWithoutH1OrX_WritesAuditEventOnly()
    {
        var db = new FakeComplianceDbContext();
        var writer = new StatutoryRegisterWriter(db);

        var result = await writer.RecordDispenseAsync(CreateRequest(
            scheduleType: RegulatoryScheduleType.None,
            controlledSubstanceType: ControlledSubstanceType.NdpsControlled));

        Assert.Equal(1, result.RecordedCount);
        Assert.Null(result.ScheduleH1EntryId);
        Assert.Null(result.ScheduleXEntryId);
        Assert.NotNull(result.AuditEventId);
        Assert.Equal(1, db.SaveChangesCallCount);

        Assert.Empty(db.ScheduleH1RegisterEntries);
        Assert.Empty(db.ScheduleXRecordEntries);

        var auditEvent = await db.ComplianceAuditEvents.SingleAsync();
        Assert.Equal("NdpsDispenseRecorded", auditEvent.Action);
    }

    [Theory]
    [InlineData(RegulatoryScheduleType.None)]
    [InlineData(RegulatoryScheduleType.ScheduleH)]
    [InlineData(RegulatoryScheduleType.ScheduleG)]
    public async Task RecordDispenseAsync_NonRegisterSchedulesWithoutNdps_ReturnsZeroAndPersistsNothing(
        RegulatoryScheduleType scheduleType)
    {
        var db = new FakeComplianceDbContext();
        var writer = new StatutoryRegisterWriter(db);

        var result = await writer.RecordDispenseAsync(CreateRequest(
            scheduleType: scheduleType,
            controlledSubstanceType: ControlledSubstanceType.None));

        Assert.Equal(0, result.RecordedCount);
        Assert.Null(result.ScheduleH1EntryId);
        Assert.Null(result.ScheduleXEntryId);
        Assert.Null(result.AuditEventId);
        Assert.Equal(0, db.SaveChangesCallCount);

        Assert.Empty(db.ScheduleH1RegisterEntries);
        Assert.Empty(db.ScheduleXRecordEntries);
        Assert.Empty(db.ComplianceAuditEvents);
    }

    private static RecordDispenseComplianceRequest CreateRequest(
        RegulatoryScheduleType scheduleType,
        ControlledSubstanceType controlledSubstanceType,
        string? duplicateCopyReference = null,
        string? duplicateCopySha256 = null)
        => new(
            SaleId: Guid.NewGuid(),
            InvoiceNumber: "INV-2026-0001",
            PrescriptionId: Guid.NewGuid(),
            PrescriptionNumber: "RX-2026-0001",
            PatientName: "Asha Devi",
            PatientAddress: "12 MG Road",
            PrescriberName: "Dr. R. Sen",
            PrescriberRegistrationNumber: "WBMC-12345",
            MedicineId: Guid.NewGuid(),
            MedicineNameSnapshot: "Test Controlled Med",
            BatchId: Guid.NewGuid(),
            BatchNumber: "B-101",
            QuantityDispensed: 5m,
            ScheduleType: scheduleType,
            ControlledSubstanceType: controlledSubstanceType,
            DuplicateCopyReference: duplicateCopyReference,
            DuplicateCopySha256: duplicateCopySha256,
            DispensedByPharmacistId: Guid.NewGuid(),
            DispensedByPharmacistName: "S. Roy",
            DispensedAtUtc: FixedDispensedAt);

    private sealed class FakeComplianceDbContext : IComplianceDbContext
    {
        public int SaveChangesCallCount { get; private set; }

        public DbSet<RegulatoryRuleMaster> RegulatoryRules { get; } = new TestDbSet<RegulatoryRuleMaster>();

        public DbSet<Prescription> Prescriptions { get; } = new TestDbSet<Prescription>();

        public DbSet<PrescriptionLine> PrescriptionLines { get; } = new TestDbSet<PrescriptionLine>();

        public DbSet<ComplianceAuditEvent> ComplianceAuditEvents { get; } = new TestDbSet<ComplianceAuditEvent>();

        public DbSet<ScheduleH1RegisterEntry> ScheduleH1RegisterEntries { get; } = new TestDbSet<ScheduleH1RegisterEntry>();

        public DbSet<ScheduleXRecordEntry> ScheduleXRecordEntries { get; } = new TestDbSet<ScheduleXRecordEntry>();

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }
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
