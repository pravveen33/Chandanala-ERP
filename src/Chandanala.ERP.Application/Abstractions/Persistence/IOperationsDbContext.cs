using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Application.Abstractions.Persistence;

public interface IOperationsDbContext
{
    DbSet<Batch> Batches { get; }
    DbSet<StockTransaction> StockTransactions { get; }
    DbSet<Sale> Sales { get; }
    DbSet<SaleItem> SaleItems { get; }
    DbSet<SalePayment> SalePayments { get; }
    DbSet<StockAdjustment> StockAdjustments { get; }
    DbSet<InvoiceSequence> InvoiceSequences { get; }
    DbSet<SalesReturn> SalesReturns { get; }
    DbSet<SalesReturnItem> SalesReturnItems { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
