using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Core.ModuleToggles;
using Chandanala.ERP.Domain.Administration.Entities;
using Chandanala.ERP.Domain.Core;
using Chandanala.ERP.Domain.Customers.Entities;
using Chandanala.ERP.Web.Components.Pages.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Web.Tests.Settings;

public sealed class FeatureToggleCentreStateTests
{
    [Fact]
    public void BeginToggleChange_FoundationalModule_IsRejected()
    {
        var state = new FeatureToggleCentreState();
        var foundational = new ModuleToggleDto(
            Guid.NewGuid(),
            ModuleToggleCatalog.D3Inventory,
            "Inventory & Batch Management",
            ModuleToggleTier.Foundational,
            true,
            [],
            1,
            DateTimeOffset.UtcNow);

        var started = state.BeginToggleChange(foundational, false);

        Assert.False(started);
        Assert.False(state.HasPendingChange);
        Assert.Contains("locked ON", state.ErrorBanner);
    }

    [Fact]
    public async Task ConfirmToggleAsync_RequiresChangedByApprovedByAndReason()
    {
        var db = new FakeCoreDbContext();
        var toggleService = new StubToggleService();
        var state = new FeatureToggleCentreState();
        var optional = new ModuleToggleDto(
            Guid.NewGuid(),
            ModuleToggleCatalog.D9OptionalAI,
            "Optional AI Capabilities",
            ModuleToggleTier.Optional,
            false,
            [],
            1,
            DateTimeOffset.UtcNow);

        Assert.True(state.BeginToggleChange(optional, true));

        // Missing ChangedBy, ApprovedBy, Reason
        Assert.False(await state.ConfirmToggleAsync(toggleService, db));
        Assert.Equal(0, toggleService.CallCount);

        state.ChangedBy = "ops-admin";
        Assert.False(await state.ConfirmToggleAsync(toggleService, db));
        Assert.Equal(0, toggleService.CallCount);

        state.ApprovedBy = "store-director";
        Assert.False(await state.ConfirmToggleAsync(toggleService, db));
        Assert.Equal(0, toggleService.CallCount);

        state.Reason = "Enable AI pilot";
        Assert.True(await state.ConfirmToggleAsync(toggleService, db));
        Assert.Equal(1, toggleService.CallCount);
        Assert.False(state.HasPendingChange);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void ShouldShowDocIntelLink_RequiresBothAiAndDocIntelEnabled(
        bool aiEnabled,
        bool docIntelEnabled,
        bool expected)
    {
        Assert.Equal(expected, FeatureToggleCentreState.ShouldShowDocIntelLink(aiEnabled, docIntelEnabled));
    }

    private sealed class StubToggleService : IModuleToggleService
    {
        public int CallCount { get; private set; }

        public Task<bool> IsEnabledAsync(string moduleKey, CancellationToken ct = default) => Task.FromResult(false);

        public Task EnsureEnabledAsync(string moduleKey, CancellationToken ct = default) => Task.CompletedTask;

        public Task<ModuleToggleDto> SetEnabledAsync(SetModuleToggleRequest request, CancellationToken ct = default)
        {
            CallCount++;
            return Task.FromResult(new ModuleToggleDto(
                Guid.NewGuid(),
                request.ModuleKey,
                request.ModuleKey,
                ModuleToggleTier.Optional,
                request.IsEnabled,
                [],
                2,
                DateTimeOffset.UtcNow));
        }
    }

    private sealed class FakeCoreDbContext : ICoreDbContext
    {
        public DbSet<Customer> Customers { get; } = new InMemoryDbSet<Customer>();
        public DbSet<User> Users { get; } = new InMemoryDbSet<User>();
        public DbSet<Role> Roles { get; } = new InMemoryDbSet<Role>();
        public DbSet<UserRole> UserRoles { get; } = new InMemoryDbSet<UserRole>();
        public DbSet<AuditLog> AuditLogs { get; } = new InMemoryDbSet<AuditLog>();
        public DbSet<ModuleToggle> ModuleToggles { get; } = new InMemoryDbSet<ModuleToggle>();
        public DbSet<ModuleToggleAuditLog> ModuleToggleAuditLogs { get; } = new InMemoryDbSet<ModuleToggleAuditLog>();
        public DbSet<PrintConfiguration> PrintConfigurations { get; } = new InMemoryDbSet<PrintConfiguration>();
        public DbSet<PrinterProfile> PrinterProfiles { get; } = new InMemoryDbSet<PrinterProfile>();
        public DbSet<OrganizationProfile> OrganizationProfiles { get; } = new InMemoryDbSet<OrganizationProfile>();
        public DbSet<Chandanala.ERP.Domain.Core.StoreSettings> StoreSettings { get; } = new InMemoryDbSet<Chandanala.ERP.Domain.Core.StoreSettings>();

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
