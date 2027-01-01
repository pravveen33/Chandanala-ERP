using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Infrastructure.Persistence;
using Chandanala.ERP.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Web.Services;

public sealed class DashboardService
{
    private readonly ICatalogDbContext _catalogDb;
    private readonly IProcurementDbContext _procurementDb;
    private readonly IOperationsDbContext _operationsDb;
    private readonly IDbContextFactory<CoreDbContext> _coreDbFactory;

    public DashboardService(
        ICatalogDbContext catalogDb,
        IProcurementDbContext procurementDb,
        IOperationsDbContext operationsDb,
        IDbContextFactory<CoreDbContext> coreDbFactory)
    {
        _catalogDb = catalogDb;
        _procurementDb = procurementDb;
        _operationsDb = operationsDb;
        _coreDbFactory = coreDbFactory;
    }

    public async Task<DashboardSummary> GetDashboardAsync()
    {
        var todayDate = DateTime.Today;
        var today = DateOnly.FromDateTime(todayDate);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        await using var coreDb = await _coreDbFactory.CreateDbContextAsync();

        return new DashboardSummary
        {
            // Sales
            TodaySales = await _operationsDb.Sales
                .Where(s => s.SaleDate == today)
                .SumAsync(s => (decimal?)s.GrandTotal) ?? 0m,

            MonthlySales = await _operationsDb.Sales
                .Where(s => s.SaleDate >= monthStart)
                .SumAsync(s => (decimal?)s.GrandTotal) ?? 0m,

            TotalBills = await _operationsDb.Sales.CountAsync(),

            AverageBillValue = await _operationsDb.Sales.AnyAsync()
                ? await _operationsDb.Sales.AverageAsync(s => s.GrandTotal)
                : 0m,

            // Inventory
            TotalMedicines = await _catalogDb.Medicines.CountAsync(),

            SupplierCount = await _procurementDb.Suppliers.CountAsync(),

            ExpiredBatchCount = await _operationsDb.Batches
                .CountAsync(b => b.ExpiryDate < today),

            ExpiringSoonCount = await _operationsDb.Batches
                .CountAsync(b =>
                    b.ExpiryDate >= today &&
                    b.ExpiryDate <= today.AddDays(30)),

            // Placeholder until stock quantity logic is implemented
            LowStockCount = 0,

            // Placeholder until inventory valuation is implemented
            InventoryValue = 0m,

            // Placeholder until purchase dashboard is implemented
            MonthlyPurchaseValue = 0m,

            // Placeholder until customer module is implemented
            CustomerCount = 0,

            AuditEventsToday = await coreDb.AuditLogs
                .CountAsync(a => a.PerformedOn.Date == todayDate),

            LastUpdated = DateTime.Now
        };
    }
}

