using Chandanala.ERP.Domain.Procurement.Entities;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Application.Abstractions.Persistence;

public interface IProcurementDbContext
{
    DbSet<Supplier> Suppliers { get; }
    DbSet<SupplierHistory> SupplierHistories { get; }
    DbSet<SupplierChangeRequest> SupplierChangeRequests { get; }
    DbSet<Purchase> Purchases { get; }
    DbSet<PurchaseItem> PurchaseItems { get; }
    void SetOriginalRowVersion(Supplier entity, uint rowVersion);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
