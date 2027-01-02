using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Administration.Entities;
using Chandanala.ERP.Domain.Core;
using Chandanala.ERP.Domain.Customers.Entities;
using Chandanala.ERP.Domain.Compliance.Security;
using Chandanala.ERP.Infrastructure.Persistence.Seeders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Infrastructure.Tests.Persistence;

public sealed class AdministrationSeederTests
{
    [Fact]
    public async Task SeedAsync_SeedsSixRolesIdempotently_WithoutDuplicates()
    {
        var db = new FakeCoreDbContext();
        db.Roles.Add(Role.Create(PharmacyRoles.Administrator, "Existing admin"));

        await AdministrationSeeder.SeedAsync(db);
        Assert.Equal(6, db.Roles.Count());
        Assert.Equal(1, db.SaveChangesCalls);

        // Second invocation must be a no-op
        await AdministrationSeeder.SeedAsync(db);
        Assert.Equal(6, db.Roles.Count());
        Assert.Equal(1, db.SaveChangesCalls);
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
        public DbSet<StoreSettings> StoreSettings { get; } = new InMemoryDbSet<StoreSettings>();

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
}
