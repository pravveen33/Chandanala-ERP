using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Reporting;
using Chandanala.ERP.Domain.Medicines.Entities;
using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Domain.Procurement.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Reporting;

public sealed class SalesStatementQueryServiceTests
{
    [Fact]
    public async Task GetStatements_AggregatesProductCompanySupplierAndDoctorAndExcludesNonCompleted()
    {
        var opsDb = new FakeOperationsDbContext();
        var catDb = new FakeCatalogDbContext();
        var procDb = new FakeProcurementDbContext();

        // Catalog setup
        var mfgA = Manufacturer.Create("MFG-A", "Cipla Ltd");
        var mfgB = Manufacturer.Create("MFG-B", "Sun Pharma");
        catDb.Manufacturers.AddRange(mfgA, mfgB);

        var med1 = Medicine.Create("MED-000001", "Dolo 650", "Paracetamol");
        med1.UpdateClassification(mfgA.Id, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var med2 = Medicine.Create("MED-000002", "Pan 40", "Pantoprazole");
        med2.UpdateClassification(mfgB.Id, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        catDb.Medicines.AddRange(med1, med2);

        // Procurement setup
        var supplier = Supplier.Create("SUP-01", "MedPlus Distributors");
        procDb.Suppliers.Add(supplier);
        var purchase = Purchase.Create(
            "PO-001", supplier.Id, "PINV-01",
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1),
            100m, 0m, 12m, 0m, 0m, 112m);
        procDb.Purchases.Add(purchase);

        // Batches: one linked to purchase/supplier, one opening-stock without PurchaseId
        var batchLinked = Batch.Create(med1.Id, "B1", new DateOnly(2027, 12, 31), 20m, 35m, 30m, 12m, 100, purchaseId: purchase.Id);
        var batchOpening = Batch.Create(med2.Id, "B2", new DateOnly(2027, 12, 31), 40m, 60m, 55m, 12m, 50, purchaseId: null);
        opsDb.Batches.AddRange(batchLinked, batchOpening);

        // Sales: two completed with normalized doctor names, one cancelled (excluded), one blank doctor
        var saleDate = new DateOnly(2026, 12, 15);
        var sale1 = Sale.Create("INV-1", saleDate, 60m, 0m, 0m, 0m, 60m, doctorName: "Dr. Rao");
        var sale2 = Sale.Create("INV-2", saleDate, 140m, 0m, 0m, 0m, 140m, doctorName: "  dr.   rao ");
        var sale3 = Sale.Create("INV-3", saleDate, 55m, 0m, 0m, 0m, 55m, doctorName: "  ");
        var cancelledSale = Sale.Create("INV-4", saleDate, 999m, 0m, 0m, 0m, 999m, doctorName: "Dr. Ignored");
        cancelledSale.SetStatus(SaleStatus.Cancelled);

        opsDb.Sales.AddRange(sale1, sale2, sale3, cancelledSale);
        opsDb.SaleItems.AddRange(
            SaleItem.Create(sale1.Id, med1.Id, batchLinked.Id, "B1", 2, 30m, 35m, 0m, 12m, 60m),
            SaleItem.Create(sale2.Id, med1.Id, batchLinked.Id, "B1", 1, 30m, 35m, 0m, 12m, 30m),
            SaleItem.Create(sale2.Id, med2.Id, batchOpening.Id, "B2", 2, 55m, 60m, 0m, 12m, 110m),
            SaleItem.Create(sale3.Id, med2.Id, batchOpening.Id, "B2", 1, 55m, 60m, 0m, 12m, 55m),
            SaleItem.Create(cancelledSale.Id, med1.Id, batchLinked.Id, "B1", 10, 30m, 35m, 0m, 12m, 300m));

        var service = new SalesStatementQueryService(opsDb, catDb, procDb);
        var filter = new SalesStatementFilter(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

        // 1. Product-wise
        var products = await service.GetProductWiseAsync(filter);
        Assert.Equal(2, products.Count);
        var dolo = Assert.Single(products, p => p.MedicineId == med1.Id);
        Assert.Equal(3, dolo.QuantitySold);
        Assert.Equal(90m, dolo.NetSales);
        Assert.Equal(60m, dolo.EstimatedCost);
        Assert.Equal(30m, dolo.EstimatedMargin);

        var pan = Assert.Single(products, p => p.MedicineId == med2.Id);
        Assert.Equal(3, pan.QuantitySold);
        Assert.Equal(165m, pan.NetSales);
        Assert.Equal(120m, pan.EstimatedCost);
        Assert.Equal(45m, pan.EstimatedMargin);

        // 2. Company-wise
        var companies = await service.GetCompanyWiseAsync(filter);
        Assert.Equal(2, companies.Count);
        var cipla = Assert.Single(companies, c => c.ManufacturerId == mfgA.Id);
        Assert.Equal("Cipla Ltd", cipla.ManufacturerName);
        Assert.Equal(1, cipla.SkusSold);
        Assert.Equal(3, cipla.QuantitySold);
        Assert.Equal(90m, cipla.NetSales);

        // 3. Supplier-wise (unassigned opening-stock bucket)
        var suppliers = await service.GetSupplierWiseAsync(filter);
        Assert.Equal(2, suppliers.Count);
        var linked = Assert.Single(suppliers, s => s.SupplierId == supplier.Id);
        Assert.Equal("MedPlus Distributors", linked.SupplierName);
        Assert.Equal(90m, linked.NetSales);
        var unassigned = Assert.Single(suppliers, s => s.SupplierId is null);
        Assert.Equal(SalesStatementQueryService.UnassignedSupplierLabel, unassigned.SupplierName);
        Assert.Equal(165m, unassigned.NetSales);

        // 4. Doctor-wise (case-insensitive / whitespace-normalized + walk-in bucket)
        var doctors = await service.GetDoctorWiseAsync(filter);
        Assert.Equal(2, doctors.Count);
        var drRao = Assert.Single(doctors, d => d.DoctorName.Equals("Dr. Rao", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(2, drRao.BillsCount);
        Assert.Equal(2, drRao.DistinctProducts);
        Assert.Equal(200m, drRao.NetSales);
        Assert.Contains("Dolo 650", drRao.PrescribedProductsSummary);
        Assert.Contains("Pan 40", drRao.PrescribedProductsSummary);

        var walkIn = Assert.Single(doctors, d => d.DoctorName == SalesStatementQueryService.UnspecifiedDoctorLabel);
        Assert.Equal(1, walkIn.BillsCount);
        Assert.Equal(55m, walkIn.NetSales);
    }

    [Fact]
    public async Task GetProductWiseAsync_PrefersCostRateSnapshotOverMutatedBatchPurchaseRateAndFallsBackWhenNull()
    {
        var opsDb = new FakeOperationsDbContext();
        var catDb = new FakeCatalogDbContext();
        var procDb = new FakeProcurementDbContext();

        var medWithSnapshot = Medicine.Create("MED-000010", "SnapMed", "Generic A");
        var medLegacy = Medicine.Create("MED-000011", "LegacyMed", "Generic B");
        catDb.Medicines.AddRange(medWithSnapshot, medLegacy);

        var batch1 = Batch.Create(medWithSnapshot.Id, "B-SNAP", new DateOnly(2027, 12, 31), 20m, 40m, 35m, 12m, 50);
        var batch2 = Batch.Create(medLegacy.Id, "B-LEG", new DateOnly(2027, 12, 31), 15m, 30m, 25m, 12m, 50);
        opsDb.Batches.AddRange(batch1, batch2);

        var saleDate = new DateOnly(2026, 12, 20);
        var sale = Sale.Create("INV-SNAP", saleDate, 120m, 0m, 0m, 0m, 120m);
        opsDb.Sales.Add(sale);
        opsDb.SaleItems.AddRange(
            SaleItem.Create(
                sale.Id, medWithSnapshot.Id, batch1.Id, "B-SNAP",
                quantity: 2, unitPrice: 35m, mrp: 40m, discountPercentage: 0m, gstPercentage: 12m, lineTotal: 70m,
                costRateSnapshot: 18.50m, soldUnitLabel: "Strip", conversionFactor: 1m),
            SaleItem.Create(
                sale.Id, medLegacy.Id, batch2.Id, "B-LEG",
                quantity: 2, unitPrice: 25m, mrp: 30m, discountPercentage: 0m, gstPercentage: 12m, lineTotal: 50m));

        // Mutate batch purchase rate after sale
        batch1.UpdatePrices(purchaseRate: 99m, mrp: 120m, sellingPrice: 110m, gstPercentage: 12m);

        var service = new SalesStatementQueryService(opsDb, catDb, procDb);
        var rows = await service.GetProductWiseAsync(new SalesStatementFilter(saleDate, saleDate));

        var snapRow = Assert.Single(rows, r => r.MedicineId == medWithSnapshot.Id);
        Assert.Equal(37m, snapRow.EstimatedCost);
        Assert.Equal(33m, snapRow.EstimatedMargin);

        var legacyRow = Assert.Single(rows, r => r.MedicineId == medLegacy.Id);
        Assert.Equal(30m, legacyRow.EstimatedCost);
        Assert.Equal(20m, legacyRow.EstimatedMargin);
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

    private sealed class FakeCatalogDbContext : ICatalogDbContext
    {
        public DbSet<Medicine> Medicines { get; } = new InMemoryDbSet<Medicine>();
        public DbSet<Category> Categories { get; } = new InMemoryDbSet<Category>();
        public DbSet<Manufacturer> Manufacturers { get; } = new InMemoryDbSet<Manufacturer>();
        public DbSet<DosageForm> DosageForms { get; } = new InMemoryDbSet<DosageForm>();
        public DbSet<RouteOfAdministration> RoutesOfAdministration { get; } = new InMemoryDbSet<RouteOfAdministration>();
        public DbSet<ReleaseType> ReleaseTypes { get; } = new InMemoryDbSet<ReleaseType>();
        public DbSet<PackagingType> PackagingTypes { get; } = new InMemoryDbSet<PackagingType>();
        public DbSet<MedicineBatch> MedicineBatches { get; } = new InMemoryDbSet<MedicineBatch>();
        public DbSet<PackType> PackTypes { get; } = new InMemoryDbSet<PackType>();
        public DbSet<PackSize> PackSizes { get; } = new InMemoryDbSet<PackSize>();
        public DbSet<UnitOfMeasure> UnitOfMeasures { get; } = new InMemoryDbSet<UnitOfMeasure>();
        public DbSet<MedicineSchedule> MedicineSchedules { get; } = new InMemoryDbSet<MedicineSchedule>();
        public DbSet<StorageCondition> StorageConditions { get; } = new InMemoryDbSet<StorageCondition>();
        public DbSet<ProductCodeSequence> ProductCodeSequences { get; } = new InMemoryDbSet<ProductCodeSequence>();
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
