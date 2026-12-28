namespace Chandanala.ERP.Application.Reporting;

public sealed record SalesStatementFilter(
    DateOnly FromDate,
    DateOnly ToDate,
    string? SearchTerm = null);

public sealed record ProductSalesStatementRow(
    Guid MedicineId,
    string ProductCode,
    string BrandName,
    string GenericName,
    int QuantitySold,
    decimal GrossSales,
    decimal Discount,
    decimal Gst,
    decimal NetSales,
    decimal EstimatedCost,
    decimal EstimatedMargin);

public sealed record CompanySalesStatementRow(
    Guid ManufacturerId,
    string ManufacturerName,
    int SkusSold,
    int QuantitySold,
    decimal NetSales,
    decimal EstimatedCost,
    decimal EstimatedMargin);

public sealed record SupplierSalesStatementRow(
    Guid? SupplierId,
    string SupplierName,
    int BatchesSold,
    int QuantitySold,
    decimal NetSales,
    decimal EstimatedCost,
    decimal EstimatedMargin);

public sealed record DoctorSalesStatementRow(
    string DoctorName,
    int BillsCount,
    int DistinctProducts,
    decimal NetSales,
    string PrescribedProductsSummary);
