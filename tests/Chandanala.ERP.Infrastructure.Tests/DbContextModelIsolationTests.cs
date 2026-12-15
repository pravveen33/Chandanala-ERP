using Chandanala.ERP.Domain.Customers.Entities;
using Chandanala.ERP.Domain.MedicineKnowledge.Entities;
using Chandanala.ERP.Domain.Medicines.Entities;
using Chandanala.ERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Chandanala.ERP.Infrastructure.Tests;

public sealed class DbContextModelIsolationTests
{
    private const string DummyConnectionString =
        "Host=localhost;Database=chandanala_test;Username=test;Password=test";
    [Fact]
    public void CoreDbContext_ContainsOnlyCoreEntities_AndExcludesCatalogEntities()
    {
        var options = new DbContextOptionsBuilder<CoreDbContext>()
            .UseNpgsql(DummyConnectionString)
            .Options;
        using var context = new CoreDbContext(options);
        var entityTypes = context.Model.GetEntityTypes()
            .Select(e => e.ClrType)
            .ToHashSet();
        Assert.Contains(typeof(Customer), entityTypes);
        Assert.Contains(typeof(MedicineKnowledge), entityTypes);
        var catalogNamespace = typeof(Medicine).Namespace;
        Assert.DoesNotContain(entityTypes, t => t.Namespace == catalogNamespace);
    }
    [Fact]
    public void CoreDbContextModelSnapshot_ContainsOnlyCoreEntities_AndExcludesCatalogEntities()
    {
        var options = new DbContextOptionsBuilder<CoreDbContext>()
            .UseNpgsql(DummyConnectionString)
            .Options;
        using var context = new CoreDbContext(options);
        var migrationsAssembly = context.GetService<IMigrationsAssembly>();
        Assert.NotNull(migrationsAssembly.ModelSnapshot);
        var snapshotEntityNames = migrationsAssembly.ModelSnapshot!.Model.GetEntityTypes()
            .Select(e => e.Name)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains(typeof(Customer).FullName!, snapshotEntityNames);
        Assert.Contains(typeof(MedicineKnowledge).FullName!, snapshotEntityNames);
        var catalogPrefix = typeof(Medicine).Namespace + ".";
        Assert.DoesNotContain(
            snapshotEntityNames,
            name => name.StartsWith(catalogPrefix, StringComparison.Ordinal));
        var snapshotTableNames = migrationsAssembly.ModelSnapshot!.Model.GetEntityTypes()
            .Select(e => e.GetTableName())
            .Where(table => table is not null)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains("Customers", snapshotTableNames);
        Assert.Contains("MedicineKnowledge", snapshotTableNames);
        Assert.DoesNotContain("Medicines", snapshotTableNames);
        Assert.DoesNotContain("Category", snapshotTableNames);
        Assert.DoesNotContain("PackSizes", snapshotTableNames);
    }
    [Fact]
    public void CatalogDbContext_ContainsOnlyCatalogEntities_InCatalogSchema()
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseNpgsql(DummyConnectionString)
            .Options;
        using var context = new CatalogDbContext(options);
        var entityTypes = context.Model.GetEntityTypes()
            .Select(e => e.ClrType)
            .ToHashSet();
        Assert.Contains(typeof(Medicine), entityTypes);
        Assert.Contains(typeof(Category), entityTypes);
        Assert.Contains(typeof(Manufacturer), entityTypes);
        Assert.Contains(typeof(DosageForm), entityTypes);
        Assert.Contains(typeof(MedicineSchedule), entityTypes);
        Assert.Contains(typeof(StorageCondition), entityTypes);
        Assert.Contains(typeof(PackType), entityTypes);
        Assert.Contains(typeof(PackSize), entityTypes);
        Assert.Contains(typeof(UnitOfMeasure), entityTypes);
        Assert.Contains(typeof(MedicineBatch), entityTypes);
        Assert.DoesNotContain(typeof(Customer), entityTypes);
        Assert.DoesNotContain(typeof(MedicineKnowledge), entityTypes);
        Assert.All(context.Model.GetEntityTypes(), e => Assert.Equal("catalog", e.GetSchema()));
    }
    [Fact]
    public void CatalogDbContextModelSnapshot_ContainsOnlyCatalogEntities_InCatalogSchema()
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseNpgsql(DummyConnectionString)
            .Options;
        using var context = new CatalogDbContext(options);
        var migrationsAssembly = context.GetService<IMigrationsAssembly>();
        Assert.NotNull(migrationsAssembly.ModelSnapshot);
        var snapshotEntityNames = migrationsAssembly.ModelSnapshot!.Model.GetEntityTypes()
            .Select(e => e.Name)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains(typeof(Medicine).FullName!, snapshotEntityNames);
        Assert.Contains(typeof(PackType).FullName!, snapshotEntityNames);
        Assert.Contains(typeof(UnitOfMeasure).FullName!, snapshotEntityNames);
        Assert.Contains(typeof(MedicineBatch).FullName!, snapshotEntityNames);
        Assert.DoesNotContain(typeof(Customer).FullName!, snapshotEntityNames);
        Assert.DoesNotContain(typeof(MedicineKnowledge).FullName!, snapshotEntityNames);
        Assert.All(
            migrationsAssembly.ModelSnapshot!.Model.GetEntityTypes(),
            e => Assert.Equal("catalog", e.GetSchema()));
    }
}
