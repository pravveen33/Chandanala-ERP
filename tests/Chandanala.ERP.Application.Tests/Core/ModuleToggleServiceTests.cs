using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Core.ModuleToggles;
using Chandanala.ERP.Domain.Administration.Entities;
using Chandanala.ERP.Domain.Core;
using Chandanala.ERP.Domain.Customers.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Core;

public sealed class ModuleToggleServiceTests
{
    private static readonly DateTimeOffset FixedUtc = new(2026, 8, 22, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(ModuleToggleCatalog.D1Wholesale)]
    [InlineData(ModuleToggleCatalog.D3Inventory)]
    [InlineData(ModuleToggleCatalog.D5Compliance)]
    [InlineData(ModuleToggleCatalog.D8IdentityAuditSecurity)]
    public async Task SetEnabledAsync_FoundationalModule_RejectsDisablingAndWritesNoAuditLog(string moduleKey)
    {
        var (db, service) = CreateHarness();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SetEnabledAsync(new SetModuleToggleRequest(
                moduleKey,
                false,
                "Attempt disable",
                "admin-1",
                "director-1")));

        Assert.True(await service.IsEnabledAsync(moduleKey));
        Assert.Empty(db.ModuleToggleAuditLogs);
    }

    [Fact]
    public async Task SetEnabledAsync_OperationalAndOptionalModules_UpdatesVersionAndAppendsAuditLog()
    {
        var (db, service) = CreateHarness();

        var posDisabled = await service.SetEnabledAsync(new SetModuleToggleRequest(
            ModuleToggleCatalog.D2RetailPos,
            false,
            "Planned POS maintenance",
            "ops-admin",
            "store-owner"));

        Assert.False(posDisabled.IsEnabled);
        Assert.Equal(2, posDisabled.Version);
        Assert.False(await service.IsEnabledAsync(ModuleToggleCatalog.D2RetailPos));

        var aiEnabled = await service.SetEnabledAsync(new SetModuleToggleRequest(
            ModuleToggleCatalog.D9OptionalAI,
            true,
            "Enable optional AI pilot",
            "ops-admin",
            "store-owner"));

        Assert.True(aiEnabled.IsEnabled);
        Assert.Equal(2, aiEnabled.Version);
        Assert.True(await service.IsEnabledAsync(ModuleToggleCatalog.D9OptionalAI));

        Assert.Equal(2, db.ModuleToggleAuditLogs.Count());
        Assert.Contains(db.ModuleToggleAuditLogs, l =>
            l.ModuleKey == ModuleToggleCatalog.D2RetailPos && l.OldIsEnabled && !l.NewIsEnabled && l.ChangedBy == "ops-admin" && l.ApprovedBy == "store-owner");
        Assert.Contains(db.ModuleToggleAuditLogs, l =>
            l.ModuleKey == ModuleToggleCatalog.D9OptionalAI && !l.OldIsEnabled && l.NewIsEnabled && l.Reason == "Enable optional AI pilot");
    }

    [Fact]
    public async Task SetEnabledAsync_EnforcesDependencyPrerequisiteOnEnableAndActiveDependentOnDisable()
    {
        var (db, service) = CreateHarness();

        // DocIntel depends on D9_OptionalAI (initially false)
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SetEnabledAsync(new SetModuleToggleRequest(
                ModuleToggleCatalog.DocIntel,
                true,
                "Try enable without prerequisite",
                "ops-admin",
                "store-owner")));

        // Enable prerequisite first, then DocIntel
        await service.SetEnabledAsync(new SetModuleToggleRequest(
            ModuleToggleCatalog.D9OptionalAI, true, "Enable AI", "ops-admin", "store-owner"));
        var docIntel = await service.SetEnabledAsync(new SetModuleToggleRequest(
            ModuleToggleCatalog.DocIntel, true, "Enable DocIntel", "ops-admin", "store-owner"));
        Assert.True(docIntel.IsEnabled);

        // Disabling D9_OptionalAI while DocIntel is enabled must fail
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SetEnabledAsync(new SetModuleToggleRequest(
                ModuleToggleCatalog.D9OptionalAI,
                false,
                "Try disable prerequisite while dependent active",
                "ops-admin",
                "store-owner")));

        Assert.True(await service.IsEnabledAsync(ModuleToggleCatalog.D9OptionalAI));
        Assert.Equal(2, db.ModuleToggleAuditLogs.Count());
    }

    [Fact]
    public async Task IsEnabledAsync_UnknownOrMissingOptionalKey_FailsClosed()
    {
        var (_, service) = CreateHarness();

        Assert.False(await service.IsEnabledAsync("Unknown_Optional_Module"));
        Assert.False(await service.IsEnabledAsync(""));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.EnsureEnabledAsync("Unknown_Optional_Module"));
    }

    [Fact]
    public async Task IsEnabledAsync_RepeatedLookups_BatchLoadsOnceWithinTtlAndRefreshesAfterInvalidation()
    {
        var db = new FakeCoreDbContext();
        foreach (var toggle in ModuleToggleCatalog.CreateDefaults())
        {
            db.ModuleToggles.Add(toggle);
        }

        var time = new MutableTimeProvider(FixedUtc);
        var service = new ModuleToggleService(db, time, TimeSpan.FromSeconds(30));

        // Multiple lookups across distinct keys should load the table exactly once.
        Assert.True(await service.IsEnabledAsync(ModuleToggleCatalog.D1Wholesale));
        Assert.True(await service.IsEnabledAsync(ModuleToggleCatalog.D2RetailPos));
        Assert.False(await service.IsEnabledAsync(ModuleToggleCatalog.D9OptionalAI));
        Assert.False(await service.IsEnabledAsync(ModuleToggleCatalog.DocIntel));
        Assert.Equal(1, db.ModuleToggleEnumerationCount);

        // Updating a toggle must immediately invalidate the cache so the next read reflects the new state.
        await service.SetEnabledAsync(new SetModuleToggleRequest(
            ModuleToggleCatalog.D9OptionalAI, true, "Enable AI", "ops-admin", "store-owner"));
        var countAfterWrite = db.ModuleToggleEnumerationCount;

        Assert.True(await service.IsEnabledAsync(ModuleToggleCatalog.D9OptionalAI));
        Assert.Equal(countAfterWrite + 1, db.ModuleToggleEnumerationCount);

        // Subsequent reads inside TTL reuse the refreshed snapshot.
        Assert.True(await service.IsEnabledAsync(ModuleToggleCatalog.D9OptionalAI));
        Assert.Equal(countAfterWrite + 1, db.ModuleToggleEnumerationCount);

        // Advancing past TTL triggers a fresh snapshot load.
        time.Advance(TimeSpan.FromSeconds(31));
        Assert.True(await service.IsEnabledAsync(ModuleToggleCatalog.D9OptionalAI));
        Assert.Equal(countAfterWrite + 2, db.ModuleToggleEnumerationCount);
    }

    private static (FakeCoreDbContext Db, ModuleToggleService Service) CreateHarness()
    {
        var db = new FakeCoreDbContext();
        foreach (var toggle in ModuleToggleCatalog.CreateDefaults())
        {
            db.ModuleToggles.Add(toggle);
        }

        return (db, new ModuleToggleService(db, new FixedTimeProvider(FixedUtc)));
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class MutableTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _now = utcNow;
        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
        public override DateTimeOffset GetUtcNow() => _now;
    }

    private sealed class FakeCoreDbContext : ICoreDbContext
    {
        private readonly InMemoryDbSet<ModuleToggle> _moduleToggles = new();

        public int ModuleToggleEnumerationCount => _moduleToggles.EnumerationCount;

        public DbSet<Customer> Customers { get; } = new InMemoryDbSet<Customer>();
        public DbSet<User> Users { get; } = new InMemoryDbSet<User>();
        public DbSet<Role> Roles { get; } = new InMemoryDbSet<Role>();
        public DbSet<UserRole> UserRoles { get; } = new InMemoryDbSet<UserRole>();
        public DbSet<AuditLog> AuditLogs { get; } = new InMemoryDbSet<AuditLog>();
        public DbSet<ModuleToggle> ModuleToggles => _moduleToggles;
        public DbSet<ModuleToggleAuditLog> ModuleToggleAuditLogs { get; } = new InMemoryDbSet<ModuleToggleAuditLog>();
        public DbSet<PrintConfiguration> PrintConfigurations { get; } = new InMemoryDbSet<PrintConfiguration>();
        public DbSet<PrinterProfile> PrinterProfiles { get; } = new InMemoryDbSet<PrinterProfile>();
        public DbSet<OrganizationProfile> OrganizationProfiles { get; } = new InMemoryDbSet<OrganizationProfile>();
        public DbSet<StoreSettings> StoreSettings { get; } = new InMemoryDbSet<StoreSettings>();

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }

    private sealed class InMemoryDbSet<TEntity> : DbSet<TEntity>, IQueryable<TEntity>, IAsyncEnumerable<TEntity>
        where TEntity : class
    {
        private readonly List<TEntity> _data = [];
        private readonly IQueryable<TEntity> _queryable;

        public int EnumerationCount { get; private set; }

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
        {
            EnumerationCount++;
            return new TestAsyncEnumerator<TEntity>(_data.GetEnumerator());
        }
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
