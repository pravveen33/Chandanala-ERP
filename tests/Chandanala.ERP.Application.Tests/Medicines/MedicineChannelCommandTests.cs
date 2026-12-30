using System.Collections;
using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Medicines.CommandHandlers;
using Chandanala.ERP.Application.Medicines.Commands;
using Chandanala.ERP.Application.Medicines.QueryHandlers;
using Chandanala.ERP.Domain.Medicines.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Medicines;

public sealed class MedicineChannelCommandTests
{
    [Fact]
    public async Task CreateAndUpdateHandlers_PersistAllowRetailAndAllowDistributionChannels()
    {
        var db = new FakeCatalogDbContext();
        var createHandler = new CreateMedicineCommandHandler(db);
        var updateHandler = new UpdateMedicineCommandHandler(db);

        var id = await createHandler.HandleAsync(new CreateMedicineCommand(
            MedicineCode: "MED-CH-001",
            BrandName: "Bulk Carton",
            GenericName: "Paracetamol",
            AllowRetailSale: false,
            AllowDistributionSale: true));

        var created = Assert.Single(db.MedicineList);
        Assert.False(created.AllowRetailSale);
        Assert.True(created.AllowDistributionSale);

        var updated = await updateHandler.HandleAsync(new UpdateMedicineCommand(
            Id: id,
            BrandName: "Retail Counter Pack",
            GenericName: "Paracetamol",
            AllowRetailSale: true,
            AllowDistributionSale: false));

        Assert.True(updated);
        Assert.True(created.AllowRetailSale);
        Assert.False(created.AllowDistributionSale);
    }

    [Fact]
    public async Task QueryHandlers_ProjectAllowRetailAndAllowDistributionChannelsToMedicineDto()
    {
        var db = new FakeCatalogDbContext();
        var med = Medicine.Create("MED-CH-002", "Clinic Only", "Amoxicillin");
        med.UpdateChannels(allowRetailSale: false, allowDistributionSale: true);
        db.MedicineList.Add(med);

        var list = await new GetMedicinesQueryHandler(db).HandleAsync();
        var fromList = Assert.Single(list);
        Assert.False(fromList.AllowRetailSale);
        Assert.True(fromList.AllowDistributionSale);

        var byId = await new GetMedicineByIdQueryHandler(db).HandleAsync(med.Id);
        Assert.NotNull(byId);
        Assert.False(byId!.AllowRetailSale);
        Assert.True(byId.AllowDistributionSale);

        var searched = await new SearchMedicineQueryHandler(db).HandleAsync("Clinic");
        var fromSearch = Assert.Single(searched);
        Assert.False(fromSearch.AllowRetailSale);
        Assert.True(fromSearch.AllowDistributionSale);
    }

    private sealed class FakeCatalogDbContext : ICatalogDbContext
    {
        public List<Medicine> MedicineList { get; } = [];

        public DbSet<Medicine> Medicines => new AsyncDbSet<Medicine>(MedicineList);
        public DbSet<Category> Categories => throw new NotSupportedException();
        public DbSet<Manufacturer> Manufacturers => throw new NotSupportedException();
        public DbSet<DosageForm> DosageForms => throw new NotSupportedException();
        public DbSet<RouteOfAdministration> RoutesOfAdministration => throw new NotSupportedException();
        public DbSet<ReleaseType> ReleaseTypes => throw new NotSupportedException();
        public DbSet<PackagingType> PackagingTypes => throw new NotSupportedException();
        public DbSet<MedicineSchedule> MedicineSchedules => throw new NotSupportedException();
        public DbSet<StorageCondition> StorageConditions => throw new NotSupportedException();
        public DbSet<PackType> PackTypes => throw new NotSupportedException();
        public DbSet<PackSize> PackSizes => throw new NotSupportedException();
        public DbSet<UnitOfMeasure> UnitOfMeasures => throw new NotSupportedException();
        public DbSet<MedicineBatch> MedicineBatches => throw new NotSupportedException();
        public DbSet<ProductCodeSequence> ProductCodeSequences => throw new NotSupportedException();

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }

    private sealed class AsyncDbSet<T>(List<T> data) : DbSet<T>, IQueryable<T>, IAsyncEnumerable<T>
        where T : class
    {
        private readonly IQueryable<T> _queryable = data.AsQueryable();

        public override Microsoft.EntityFrameworkCore.Metadata.IEntityType EntityType => throw new NotSupportedException();

        public override ValueTask<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<T>> AddAsync(
            T entity,
            CancellationToken cancellationToken = default)
        {
            data.Add(entity);
            return ValueTask.FromResult<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<T>>(null!);
        }

        public Type ElementType => _queryable.ElementType;
        public Expression Expression => _queryable.Expression;
        public IQueryProvider Provider => new AsyncQueryProvider<T>(_queryable.Provider);
        public IEnumerator<T> GetEnumerator() => data.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => data.GetEnumerator();
        public override IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
            new AsyncEnumerator<T>(data.GetEnumerator());
    }

    private sealed class AsyncQueryProvider<TEntity>(IQueryProvider inner) : IAsyncQueryProvider
    {
        public IQueryable CreateQuery(Expression expression) => new AsyncEnumerable<TEntity>(expression);
        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new AsyncEnumerable<TElement>(expression);
        public object? Execute(Expression expression) => inner.Execute(expression);
        public TResult Execute<TResult>(Expression expression) => inner.Execute<TResult>(expression);
        public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
        {
            var resultType = typeof(TResult).GetGenericArguments()[0];
            var exec = typeof(IQueryProvider).GetMethods()
                .Single(m => m.Name == nameof(IQueryProvider.Execute) && m.IsGenericMethod && m.GetParameters().Length == 1)
                .MakeGenericMethod(resultType)
                .Invoke(inner, [expression]);

            return (TResult)typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(resultType).Invoke(null, [exec])!;
        }
    }

    private sealed class AsyncEnumerable<T>(Expression expression) : EnumerableQuery<T>(expression), IAsyncEnumerable<T>, IQueryable<T>
    {
        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
            new AsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
        IQueryProvider IQueryable.Provider => new AsyncQueryProvider<T>(this);
    }

    private sealed class AsyncEnumerator<T>(IEnumerator<T> inner) : IAsyncEnumerator<T>
    {
        public T Current => inner.Current;
        public ValueTask<bool> MoveNextAsync() => new(inner.MoveNext());
        public ValueTask DisposeAsync()
        {
            inner.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
