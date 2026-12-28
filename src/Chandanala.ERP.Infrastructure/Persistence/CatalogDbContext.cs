using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Medicines.Entities;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Infrastructure.Persistence;

public sealed class CatalogDbContext : DbContext, ICatalogDbContext
{
    public CatalogDbContext(DbContextOptions<CatalogDbContext> options)
        : base(options)
    {
    }
    public DbSet<Medicine> Medicines => Set<Medicine>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Manufacturer> Manufacturers => Set<Manufacturer>();
    public DbSet<DosageForm> DosageForms => Set<DosageForm>();
    public DbSet<RouteOfAdministration> RoutesOfAdministration => Set<RouteOfAdministration>();
    public DbSet<ReleaseType> ReleaseTypes => Set<ReleaseType>();
    public DbSet<PackagingType> PackagingTypes => Set<PackagingType>();
    public DbSet<MedicineSchedule> MedicineSchedules => Set<MedicineSchedule>();
    public DbSet<StorageCondition> StorageConditions => Set<StorageCondition>();
    public DbSet<PackType> PackTypes => Set<PackType>();
    public DbSet<PackSize> PackSizes => Set<PackSize>();
    public DbSet<UnitOfMeasure> UnitOfMeasures => Set<UnitOfMeasure>();
    public DbSet<MedicineBatch> MedicineBatches => Set<MedicineBatch>();
    public DbSet<ProductCodeSequence> ProductCodeSequences => Set<ProductCodeSequence>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("catalog");
        var catalogNamespace = typeof(Medicine).Namespace;
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(CatalogDbContext).Assembly,
            t => t.GetInterfaces().Any(i =>
                i.IsGenericType &&
                i.GetGenericTypeDefinition() == typeof(IEntityTypeConfiguration<>) &&
                i.GetGenericArguments()[0].Namespace == catalogNamespace));
    }
}
