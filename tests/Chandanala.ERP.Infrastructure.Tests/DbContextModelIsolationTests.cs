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
        var snapshotEntityTypes = migrationsAssembly.ModelSnapshot!.Model.GetEntityTypes()
            .Select(e => e.ClrType)
            .ToHashSet();
        Assert.Contains(typeof(Customer), snapshotEntityTypes);
        Assert.Contains(typeof(MedicineKnowledge), snapshotEntityTypes);
        var catalogNamespace = typeof(Medicine).Namespace;
        Assert.DoesNotContain(snapshotEntityTypes, t => t.Namespace == catalogNamespace);
    }
    [Fact]
    public void CatalogDbContext_ContainsOnlyCatalogEntities_AndExcludesCoreEntities()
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
    }
}
