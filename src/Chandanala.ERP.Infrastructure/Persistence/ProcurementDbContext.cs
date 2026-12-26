using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Procurement.Entities;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Infrastructure.Persistence;

public sealed class ProcurementDbContext : DbContext, IProcurementDbContext
{
    public ProcurementDbContext(DbContextOptions<ProcurementDbContext> options)
        : base(options)
    {
    }
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<SupplierHistory> SupplierHistories => Set<SupplierHistory>();
    public DbSet<SupplierChangeRequest> SupplierChangeRequests => Set<SupplierChangeRequest>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<PurchaseItem> PurchaseItems => Set<PurchaseItem>();
    public DbSet<PurchaseReturn> PurchaseReturns => Set<PurchaseReturn>();
    public DbSet<PurchaseReturnItem> PurchaseReturnItems => Set<PurchaseReturnItem>();
    public void SetOriginalRowVersion(Supplier entity, uint rowVersion)
    {
        Entry(entity).Property(e => e.RowVersion).OriginalValue = rowVersion;
    }
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(ProcurementDbContext).Assembly,
            type => type.Namespace?.Contains(".Configurations.Procurement") == true);
    }
}
