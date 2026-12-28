using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Domain.Operations.Services;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Reporting;

public sealed class SalesStatementQueryService : ISalesStatementQueryService
{
    public const string UnassignedSupplierLabel = "Unassigned / Opening Stock";
    public const string UnassignedManufacturerLabel = "Unassigned Manufacturer";
    public const string UnspecifiedDoctorLabel = "Walk-in / Unspecified";

    private readonly IOperationsDbContext _operationsDb;
    private readonly ICatalogDbContext _catalogDb;
    private readonly IProcurementDbContext _procurementDb;

    public SalesStatementQueryService(
        IOperationsDbContext operationsDb,
        ICatalogDbContext catalogDb,
        IProcurementDbContext procurementDb)
    {
        _operationsDb = operationsDb ?? throw new ArgumentNullException(nameof(operationsDb));
        _catalogDb = catalogDb ?? throw new ArgumentNullException(nameof(catalogDb));
        _procurementDb = procurementDb ?? throw new ArgumentNullException(nameof(procurementDb));
    }

    public async Task<IReadOnlyList<ProductSalesStatementRow>> GetProductWiseAsync(
        SalesStatementFilter filter,
        CancellationToken cancellationToken = default)
    {
        var context = await LoadContextAsync(filter, cancellationToken);
        if (context.Items.Count == 0)
        {
            return Array.Empty<ProductSalesStatementRow>();
        }

        var rows = context.Items
            .GroupBy(i => i.MedicineId)
            .Select(g =>
            {
                context.Medicines.TryGetValue(g.Key, out var medicine);
                decimal gross = 0m;
                decimal discount = 0m;
                decimal gst = 0m;
                decimal net = 0m;
                decimal cost = 0m;
                int qty = 0;

                foreach (var item in g)
                {
                    var lineGross = Math.Round(item.Quantity * item.UnitPrice, 2, MidpointRounding.AwayFromZero);
                    var lineDiscount = Math.Round(lineGross * (item.DiscountPercentage / 100m), 2, MidpointRounding.AwayFromZero);
                    var lineGst = RetailPricingCalculator.ExtractInclusiveGst(item.LineTotal, item.GstPercentage).GstAmount;
                    var lineCost = ResolveLineCost(item, context.Batches);

                    qty += item.Quantity;
                    gross += lineGross;
                    discount += lineDiscount;
                    gst += lineGst;
                    net += item.LineTotal;
                    cost += lineCost;
                }

                return new ProductSalesStatementRow(
                    MedicineId: g.Key,
                    ProductCode: medicine?.MedicineCode ?? string.Empty,
                    BrandName: medicine?.BrandName ?? "Unknown Product",
                    GenericName: medicine?.GenericName ?? string.Empty,
                    QuantitySold: qty,
                    GrossSales: gross,
                    Discount: discount,
                    Gst: gst,
                    NetSales: net,
                    EstimatedCost: cost,
                    EstimatedMargin: net - cost);
            });

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim();
            rows = rows.Where(r =>
                r.ProductCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                r.BrandName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                r.GenericName.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        return rows
            .OrderByDescending(r => r.NetSales)
            .ThenBy(r => r.BrandName)
            .ToList();
    }

    public async Task<IReadOnlyList<CompanySalesStatementRow>> GetCompanyWiseAsync(
        SalesStatementFilter filter,
        CancellationToken cancellationToken = default)
    {
        var context = await LoadContextAsync(filter, cancellationToken);
        if (context.Items.Count == 0)
        {
            return Array.Empty<CompanySalesStatementRow>();
        }

        var rows = context.Items
            .GroupBy(i => context.Medicines.TryGetValue(i.MedicineId, out var med) ? med.ManufacturerId : Guid.Empty)
            .Select(g =>
            {
                var manufacturerName = g.Key != Guid.Empty && context.Manufacturers.TryGetValue(g.Key, out var name)
                    ? name
                    : UnassignedManufacturerLabel;

                decimal net = 0m;
                decimal cost = 0m;
                int qty = 0;
                var skus = new HashSet<Guid>();

                foreach (var item in g)
                {
                    skus.Add(item.MedicineId);
                    qty += item.Quantity;
                    net += item.LineTotal;
                    cost += ResolveLineCost(item, context.Batches);
                }

                return new CompanySalesStatementRow(
                    ManufacturerId: g.Key,
                    ManufacturerName: manufacturerName,
                    SkusSold: skus.Count,
                    QuantitySold: qty,
                    NetSales: net,
                    EstimatedCost: cost,
                    EstimatedMargin: net - cost);
            });

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim();
            rows = rows.Where(r => r.ManufacturerName.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        return rows
            .OrderByDescending(r => r.NetSales)
            .ThenBy(r => r.ManufacturerName)
            .ToList();
    }

    public async Task<IReadOnlyList<SupplierSalesStatementRow>> GetSupplierWiseAsync(
        SalesStatementFilter filter,
        CancellationToken cancellationToken = default)
    {
        var context = await LoadContextAsync(filter, cancellationToken);
        if (context.Items.Count == 0)
        {
            return Array.Empty<SupplierSalesStatementRow>();
        }

        var rows = context.Items
            .GroupBy(i =>
            {
                if (context.Batches.TryGetValue(i.BatchId, out var batch) &&
                    batch.PurchaseId.HasValue &&
                    context.PurchaseSuppliers.TryGetValue(batch.PurchaseId.Value, out var supplierId) &&
                    context.Suppliers.ContainsKey(supplierId))
                {
                    return (Guid?)supplierId;
                }

                return null;
            })
            .Select(g =>
            {
                var supplierName = g.Key.HasValue && context.Suppliers.TryGetValue(g.Key.Value, out var name)
                    ? name
                    : UnassignedSupplierLabel;

                decimal net = 0m;
                decimal cost = 0m;
                int qty = 0;
                var batches = new HashSet<Guid>();

                foreach (var item in g)
                {
                    batches.Add(item.BatchId);
                    qty += item.Quantity;
                    net += item.LineTotal;
                    cost += ResolveLineCost(item, context.Batches);
                }

                return new SupplierSalesStatementRow(
                    SupplierId: g.Key,
                    SupplierName: supplierName,
                    BatchesSold: batches.Count,
                    QuantitySold: qty,
                    NetSales: net,
                    EstimatedCost: cost,
                    EstimatedMargin: net - cost);
            });

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim();
            rows = rows.Where(r => r.SupplierName.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        return rows
            .OrderByDescending(r => r.NetSales)
            .ThenBy(r => r.SupplierName)
            .ToList();
    }

    public async Task<IReadOnlyList<DoctorSalesStatementRow>> GetDoctorWiseAsync(
        SalesStatementFilter filter,
        CancellationToken cancellationToken = default)
    {
        var context = await LoadContextAsync(filter, cancellationToken);
        if (context.Sales.Count == 0)
        {
            return Array.Empty<DoctorSalesStatementRow>();
        }

        var itemsBySale = context.Items
            .GroupBy(i => i.SaleId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var rows = context.Sales
            .GroupBy(s => NormalizeDoctorKey(s.DoctorName))
            .Select(g =>
            {
                var displayName = g.Key.Length == 0
                    ? UnspecifiedDoctorLabel
                    : NormalizeWhitespace(g.First().DoctorName)!;

                var doctorItems = g
                    .SelectMany(s => itemsBySale.TryGetValue(s.Id, out var list) ? list : Enumerable.Empty<SaleItemSnapshot>())
                    .ToList();

                var productQty = doctorItems
                    .GroupBy(i => i.MedicineId)
                    .Select(pg => new
                    {
                        Name = context.Medicines.TryGetValue(pg.Key, out var med) ? med.BrandName : "Unknown Product",
                        Qty = pg.Sum(x => x.Quantity)
                    })
                    .OrderByDescending(x => x.Qty)
                    .ThenBy(x => x.Name)
                    .ToList();

                var summary = productQty.Count == 0
                    ? "—"
                    : productQty.Count <= 5
                        ? string.Join(", ", productQty.Select(p => p.Name))
                        : $"{string.Join(", ", productQty.Take(5).Select(p => p.Name))} (+{productQty.Count - 5} more)";

                return new DoctorSalesStatementRow(
                    DoctorName: displayName,
                    BillsCount: g.Count(),
                    DistinctProducts: productQty.Count,
                    NetSales: doctorItems.Count > 0 ? doctorItems.Sum(i => i.LineTotal) : g.Sum(s => s.GrandTotal),
                    PrescribedProductsSummary: summary);
            });

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim();
            rows = rows.Where(r =>
                r.DoctorName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                r.PrescribedProductsSummary.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        return rows
            .OrderByDescending(r => r.NetSales)
            .ThenBy(r => r.DoctorName)
            .ToList();
    }

    private async Task<StatementQueryContext> LoadContextAsync(
        SalesStatementFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);

        if (filter.FromDate > filter.ToDate)
        {
            throw new ArgumentException("FromDate cannot be later than ToDate.", nameof(filter));
        }

        var sales = await _operationsDb.Sales.AsNoTracking()
            .Where(s => s.SaleDate >= filter.FromDate
                && s.SaleDate <= filter.ToDate
                && s.Status == SaleStatus.Completed)
            .Select(s => new SaleSnapshot(s.Id, s.DoctorName, s.GrandTotal))
            .ToListAsync(cancellationToken);

        if (sales.Count == 0)
        {
            return StatementQueryContext.Empty;
        }

        var saleIds = sales.Select(s => s.Id).ToList();
        var items = await _operationsDb.SaleItems.AsNoTracking()
            .Where(i => saleIds.Contains(i.SaleId))
            .Select(i => new SaleItemSnapshot(
                i.SaleId,
                i.MedicineId,
                i.BatchId,
                i.Quantity,
                i.UnitPrice,
                i.DiscountPercentage,
                i.GstPercentage,
                i.LineTotal,
                i.CostRateSnapshot))
            .ToListAsync(cancellationToken);

        var batchIds = items.Select(i => i.BatchId).Distinct().ToList();
        var batches = batchIds.Count == 0
            ? new Dictionary<Guid, BatchSnapshot>()
            : await _operationsDb.Batches.AsNoTracking()
                .Where(b => batchIds.Contains(b.Id))
                .Select(b => new BatchSnapshot(b.Id, b.PurchaseId, b.PurchaseRate))
                .ToDictionaryAsync(b => b.Id, cancellationToken);

        var medicineIds = items.Select(i => i.MedicineId).Distinct().ToList();
        var medicines = medicineIds.Count == 0
            ? new Dictionary<Guid, MedicineSnapshot>()
            : await _catalogDb.Medicines.AsNoTracking()
                .Where(m => medicineIds.Contains(m.Id))
                .Select(m => new MedicineSnapshot(m.Id, m.MedicineCode, m.BrandName, m.GenericName, m.ManufacturerId))
                .ToDictionaryAsync(m => m.Id, cancellationToken);

        var manufacturerIds = medicines.Values
            .Select(m => m.ManufacturerId)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();
        var manufacturers = manufacturerIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _catalogDb.Manufacturers.AsNoTracking()
                .Where(m => manufacturerIds.Contains(m.Id))
                .Select(m => new { m.Id, m.Name })
                .ToDictionaryAsync(m => m.Id, m => m.Name, cancellationToken);

        var purchaseIds = batches.Values
            .Where(b => b.PurchaseId.HasValue)
            .Select(b => b.PurchaseId!.Value)
            .Distinct()
            .ToList();
        var purchaseSuppliers = purchaseIds.Count == 0
            ? new Dictionary<Guid, Guid>()
            : await _procurementDb.Purchases.AsNoTracking()
                .Where(p => purchaseIds.Contains(p.Id))
                .Select(p => new { p.Id, p.SupplierId })
                .ToDictionaryAsync(p => p.Id, p => p.SupplierId, cancellationToken);

        var supplierIds = purchaseSuppliers.Values
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();
        var suppliers = supplierIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _procurementDb.Suppliers.AsNoTracking()
                .Where(s => supplierIds.Contains(s.Id))
                .Select(s => new { s.Id, s.SupplierName })
                .ToDictionaryAsync(s => s.Id, s => s.SupplierName, cancellationToken);

        return new StatementQueryContext(
            sales,
            items,
            batches,
            medicines,
            manufacturers,
            purchaseSuppliers,
            suppliers);
    }

    private static string NormalizeDoctorKey(string? doctorName)
    {
        var normalized = NormalizeWhitespace(doctorName);
        return normalized is null ? string.Empty : normalized.ToUpperInvariant();
    }

    private static string? NormalizeWhitespace(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return string.Join(
            ' ',
            value.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static decimal ResolveLineCost(
        SaleItemSnapshot item,
        IReadOnlyDictionary<Guid, BatchSnapshot> batches)
    {
        if (item.CostRateSnapshot.HasValue)
        {
            return Math.Round(item.CostRateSnapshot.Value * item.Quantity, 2, MidpointRounding.AwayFromZero);
        }

        return batches.TryGetValue(item.BatchId, out var batch)
            ? Math.Round(batch.PurchaseRate * item.Quantity, 2, MidpointRounding.AwayFromZero)
            : 0m;
    }

    private sealed record SaleSnapshot(Guid Id, string? DoctorName, decimal GrandTotal);

    private sealed record SaleItemSnapshot(
        Guid SaleId,
        Guid MedicineId,
        Guid BatchId,
        int Quantity,
        decimal UnitPrice,
        decimal DiscountPercentage,
        decimal GstPercentage,
        decimal LineTotal,
        decimal? CostRateSnapshot);

    private sealed record BatchSnapshot(Guid Id, Guid? PurchaseId, decimal PurchaseRate);

    private sealed record MedicineSnapshot(
        Guid Id,
        string MedicineCode,
        string BrandName,
        string GenericName,
        Guid ManufacturerId);

    private sealed record StatementQueryContext(
        IReadOnlyList<SaleSnapshot> Sales,
        IReadOnlyList<SaleItemSnapshot> Items,
        IReadOnlyDictionary<Guid, BatchSnapshot> Batches,
        IReadOnlyDictionary<Guid, MedicineSnapshot> Medicines,
        IReadOnlyDictionary<Guid, string> Manufacturers,
        IReadOnlyDictionary<Guid, Guid> PurchaseSuppliers,
        IReadOnlyDictionary<Guid, string> Suppliers)
    {
        public static StatementQueryContext Empty { get; } = new(
            Array.Empty<SaleSnapshot>(),
            Array.Empty<SaleItemSnapshot>(),
            new Dictionary<Guid, BatchSnapshot>(),
            new Dictionary<Guid, MedicineSnapshot>(),
            new Dictionary<Guid, string>(),
            new Dictionary<Guid, Guid>(),
            new Dictionary<Guid, string>());
    }
}
