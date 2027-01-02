using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Infrastructure.Persistence.Configurations.Inventory;
using ChandanalaCore.Inventory;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Infrastructure.Persistence;

public sealed class OperationsDbContext : DbContext, IOperationsDbContext
{
    public OperationsDbContext(DbContextOptions<OperationsDbContext> options)
        : base(options)
    {
    }
    public DbSet<Batch> Batches => Set<Batch>();
    public DbSet<StockTransaction> StockTransactions => Set<StockTransaction>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<SalePayment> SalePayments => Set<SalePayment>();
    public DbSet<StockAdjustment> StockAdjustments => Set<StockAdjustment>();
    public DbSet<SalesReturn> SalesReturns => Set<SalesReturn>();
    public DbSet<SalesReturnItem> SalesReturnItems => Set<SalesReturnItem>();
    public DbSet<InvoiceSequence> InvoiceSequences => Set<InvoiceSequence>();
    public DbSet<StockLedgerEntry> StockLedgerEntries => Set<StockLedgerEntry>();
    public DbSet<InventoryLocation> InventoryLocations => Set<InventoryLocation>();
    public DbSet<StockReservation> StockReservations => Set<StockReservation>();
    public DbSet<StockTransfer> StockTransfers => Set<StockTransfer>();
    public DbSet<StockTransferLine> StockTransferLines => Set<StockTransferLine>();
    public DbSet<StockCount> StockCounts => Set<StockCount>();
    public DbSet<StockCountItem> StockCountItems => Set<StockCountItem>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<SalaryRun> SalaryRuns => Set<SalaryRun>();
    public DbSet<SalarySlip> SalarySlips => Set<SalarySlip>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(OperationsDbContext).Assembly,
            type => type.Namespace?.Contains(".Configurations.Operations") == true);
        modelBuilder.ApplyConfiguration(new StockLedgerEntryConfiguration());
    }
}
