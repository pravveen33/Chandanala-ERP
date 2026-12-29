using System.Globalization;
using Chandanala.ERP.Domain.Mdm;

namespace Chandanala.ERP.Application.Mdm;

public sealed record RaintechExceptionRow(
    string FiscalYear,
    string SourceFile,
    string MovementId,
    string ProductId,
    string TransactionReference,
    string Issue,
    ExternalReferenceStatus Status);

public sealed record RaintechFiscalYearReport(
    string FiscalYear,
    bool ManifestVerified,
    string? FailureReason,
    IReadOnlyDictionary<string, int> RowCounts,
    int DistinctProductIds,
    int DistinctSupplierIds,
    int DistinctCustomerIds,
    int PurchaseDetailsMissingProductName,
    decimal TotalCgstAmount,
    decimal TotalSgstAmount,
    decimal TotalIgstAmount,
    decimal TotalGrandAmount,
    decimal StockInQuantity,
    decimal StockOutQuantity,
    decimal StockNetVariance,
    decimal PurchaseDetailsTotalQty,
    decimal SalesDetailsTotalQty,
    IReadOnlyList<RaintechExceptionRow> Exceptions)
{
    public decimal ExpectedNetFromDocuments => PurchaseDetailsTotalQty - SalesDetailsTotalQty;

    public decimal MovementVsDocumentVariance => StockNetVariance - ExpectedNetFromDocuments;
}

public sealed record RaintechReconciliationReport(
    IReadOnlyList<RaintechFiscalYearReport> FiscalYears,
    int TotalDistinctProductIds,
    int TotalDistinctSupplierIds,
    int TotalDistinctCustomerIds,
    int TotalPurchaseDetailsMissingProductName,
    decimal GrandTotalCgstAmount,
    decimal GrandTotalSgstAmount,
    decimal GrandTotalIgstAmount,
    decimal GrandTotalAmount,
    decimal GrandStockInQuantity,
    decimal GrandStockOutQuantity,
    decimal GrandStockNetVariance,
    decimal GrandPurchaseDetailsTotalQty,
    decimal GrandSalesDetailsTotalQty,
    IReadOnlyList<RaintechExceptionRow> AllExceptions)
{
    public decimal GrandExpectedNetFromDocuments => GrandPurchaseDetailsTotalQty - GrandSalesDetailsTotalQty;

    public decimal GrandMovementVsDocumentVariance => GrandStockNetVariance - GrandExpectedNetFromDocuments;
}

/// <summary>
/// Read-only dry-run reconciler for Raintech fiscal-year CSV exports.
/// Performs zero database writes and never modifies source files or auto-deduplicates exception rows.
/// </summary>
public static class RaintechStagingReconciler
{
    public const string ManifestFileName = "MANIFEST-SHA256.csv";

    public static RaintechReconciliationReport ReconcileRootDirectory(string rootDirectoryPath)
    {
        if (string.IsNullOrWhiteSpace(rootDirectoryPath))
            throw new ArgumentException("Root directory path is required.", nameof(rootDirectoryPath));

        if (!Directory.Exists(rootDirectoryPath))
            throw new DirectoryNotFoundException($"Staging directory not found: '{rootDirectoryPath}'.");

        var fyDirs = Directory.GetDirectories(rootDirectoryPath)
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var reports = new List<RaintechFiscalYearReport>(fyDirs.Count);
        var allProductIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var allSupplierIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var allCustomerIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var allExceptions = new List<RaintechExceptionRow>();

        foreach (var fyDir in fyDirs)
        {
            var fyName = Path.GetFileName(fyDir);
            var (fyReport, productIds, supplierIds, customerIds) = ReconcileFiscalYearInternal(fyDir, fyName);
            reports.Add(fyReport);
            allProductIds.UnionWith(productIds);
            allSupplierIds.UnionWith(supplierIds);
            allCustomerIds.UnionWith(customerIds);
            allExceptions.AddRange(fyReport.Exceptions);
        }

        return new RaintechReconciliationReport(
            FiscalYears: reports,
            TotalDistinctProductIds: allProductIds.Count,
            TotalDistinctSupplierIds: allSupplierIds.Count,
            TotalDistinctCustomerIds: allCustomerIds.Count,
            TotalPurchaseDetailsMissingProductName: reports.Sum(r => r.PurchaseDetailsMissingProductName),
            GrandTotalCgstAmount: reports.Sum(r => r.TotalCgstAmount),
            GrandTotalSgstAmount: reports.Sum(r => r.TotalSgstAmount),
            GrandTotalIgstAmount: reports.Sum(r => r.TotalIgstAmount),
            GrandTotalAmount: reports.Sum(r => r.TotalGrandAmount),
            GrandStockInQuantity: reports.Sum(r => r.StockInQuantity),
            GrandStockOutQuantity: reports.Sum(r => r.StockOutQuantity),
            GrandStockNetVariance: reports.Sum(r => r.StockNetVariance),
            GrandPurchaseDetailsTotalQty: reports.Sum(r => r.PurchaseDetailsTotalQty),
            GrandSalesDetailsTotalQty: reports.Sum(r => r.SalesDetailsTotalQty),
            AllExceptions: allExceptions);
    }

    public static RaintechFiscalYearReport ReconcileFiscalYearDirectory(string fiscalYearDirectoryPath, string? fiscalYearLabel = null)
    {
        if (string.IsNullOrWhiteSpace(fiscalYearDirectoryPath))
            throw new ArgumentException("Fiscal year directory path is required.", nameof(fiscalYearDirectoryPath));

        var label = string.IsNullOrWhiteSpace(fiscalYearLabel)
            ? Path.GetFileName(fiscalYearDirectoryPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            : fiscalYearLabel.Trim();

        var (report, _, _, _) = ReconcileFiscalYearInternal(fiscalYearDirectoryPath, label);
        return report;
    }

    private static (
        RaintechFiscalYearReport Report,
        HashSet<string> ProductIds,
        HashSet<string> SupplierIds,
        HashSet<string> CustomerIds) ReconcileFiscalYearInternal(string directoryPath, string fiscalYear)
    {
        var rowCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var productIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var supplierIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var customerIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var exceptions = new List<RaintechExceptionRow>();

        var manifestPath = Path.Combine(directoryPath, ManifestFileName);
        if (!File.Exists(manifestPath))
        {
            return (
                CreateFailedReport(fiscalYear, $"Missing manifest file '{ManifestFileName}'."),
                productIds,
                supplierIds,
                customerIds);
        }

        var manifestCsv = ReadAllTextReadOnly(manifestPath);
        IReadOnlyList<ManifestVerificationItem> verificationItems;
        try
        {
            verificationItems = RaintechManifestVerifier.VerifyDirectory(directoryPath, manifestCsv);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            return (
                CreateFailedReport(fiscalYear, $"Invalid manifest: {ex.Message}"),
                productIds,
                supplierIds,
                customerIds);
        }

        var failedItems = verificationItems
            .Where(i => i.Status != ManifestVerificationStatus.Pass)
            .ToList();

        if (failedItems.Count > 0)
        {
            var reason = string.Join(
                "; ",
                failedItems.Select(f => $"{f.FileName}: {f.Status}"));
            return (
                CreateFailedReport(fiscalYear, $"Manifest verification failed ({reason})."),
                productIds,
                supplierIds,
                customerIds);
        }

        int missingProductNames = 0;
        decimal purchaseHeaderCgst = 0m, purchaseHeaderSgst = 0m, purchaseHeaderIgst = 0m;
        decimal purchaseDetailCgst = 0m, purchaseDetailSgst = 0m, purchaseDetailIgst = 0m;
        bool hasPurchaseHeaderTax = false;
        decimal salesHeaderCgst = 0m, salesHeaderSgst = 0m, salesHeaderIgst = 0m;
        decimal salesDetailCgst = 0m, salesDetailSgst = 0m, salesDetailIgst = 0m;
        bool hasSalesHeaderTax = false;
        decimal totalGrand = 0m;
        decimal stockIn = 0m;
        decimal stockOut = 0m;
        decimal purchaseQty = 0m;
        decimal salesQty = 0m;

        // Parse known CSV files if present
        ParseCsvIfExists(directoryPath, "Purchases.csv", rowCounts, (headers, row) =>
        {
            var map = RaintechHeaderNormalizer.NormalizeHeaders("Purchases.csv", headers);
            AddDistinct(supplierIds, GetMappedValue(row, map, "SupplierID", "SupplierId"));
            if (HasAnyColumn(row, "CGSTAmt", "CGST", "SGSTAmt", "SGST", "IGSTAmt", "IGST"))
            {
                hasPurchaseHeaderTax = true;
                purchaseHeaderCgst += ParseDecimal(GetMappedValue(row, map, "CGSTAmt", "CGST"));
                purchaseHeaderSgst += ParseDecimal(GetMappedValue(row, map, "SGSTAmt", "SGST"));
                purchaseHeaderIgst += ParseDecimal(GetMappedValue(row, map, "IGSTAmt", "IGST"));
            }
            totalGrand += ParseDecimal(GetMappedValue(row, map, "GrandTotal"));
        });

        ParseCsvIfExists(directoryPath, "Purchase_Details.csv", rowCounts, (headers, row) =>
        {
            var map = RaintechHeaderNormalizer.NormalizeHeaders("Purchase_Details.csv", headers);
            AddDistinct(productIds, GetMappedValue(row, map, "ProductID", "ProductId"));
            var productName = GetMappedValue(row, map, "ProductName", "ProdName");
            if (string.IsNullOrWhiteSpace(productName))
            {
                missingProductNames++;
            }

            purchaseDetailCgst += ParseDecimal(GetMappedValue(row, map, "CGSTAmt", "CGST"));
            purchaseDetailSgst += ParseDecimal(GetMappedValue(row, map, "SGSTAmt", "SGST"));
            purchaseDetailIgst += ParseDecimal(GetMappedValue(row, map, "IGSTAmt", "IGST"));
            purchaseQty += ParseDecimal(GetMappedValue(row, map, "Qty", "Quantity"));
            purchaseQty += ParseDecimal(GetMappedValue(row, map, "FreeQty"));
        });

        ParseCsvIfExists(directoryPath, "Sales.csv", rowCounts, (headers, row) =>
        {
            var map = RaintechHeaderNormalizer.NormalizeHeaders("Sales.csv", headers);
            AddDistinct(customerIds, GetMappedValue(row, map, "Customer_ID", "CustomerID", "CustomerId"));
            if (HasAnyColumn(row, "CGSTAmt", "CGST", "SGSTAmt", "SGST", "IGSTAmt", "IGST"))
            {
                hasSalesHeaderTax = true;
                salesHeaderCgst += ParseDecimal(GetMappedValue(row, map, "CGSTAmt", "CGST"));
                salesHeaderSgst += ParseDecimal(GetMappedValue(row, map, "SGSTAmt", "SGST"));
                salesHeaderIgst += ParseDecimal(GetMappedValue(row, map, "IGSTAmt", "IGST"));
            }
            totalGrand += ParseDecimal(GetMappedValue(row, map, "GrandTotal"));
        });

        ParseCsvIfExists(directoryPath, "Sales_Details.csv", rowCounts, (headers, row) =>
        {
            var map = RaintechHeaderNormalizer.NormalizeHeaders("Sales_Details.csv", headers);
            AddDistinct(productIds, GetMappedValue(row, map, "ProductID", "ProductId"));
            salesDetailCgst += ParseDecimal(GetMappedValue(row, map, "CGSTAmt", "CGST"));
            salesDetailSgst += ParseDecimal(GetMappedValue(row, map, "SGSTAmt", "SGST"));
            salesDetailIgst += ParseDecimal(GetMappedValue(row, map, "IGSTAmt", "IGST"));
            salesQty += ParseDecimal(GetMappedValue(row, map, "Qty", "Quantity"));
            salesQty += ParseDecimal(GetMappedValue(row, map, "FreeQty"));
        });

        // Prefer non-zero header GST; fall back to detail GST when header lacks tax columns or sums to 0.00 (no double-counting)
        bool usePurchaseHeaderTax = hasPurchaseHeaderTax && (purchaseHeaderCgst != 0m || purchaseHeaderSgst != 0m || purchaseHeaderIgst != 0m);
        bool useSalesHeaderTax = hasSalesHeaderTax && (salesHeaderCgst != 0m || salesHeaderSgst != 0m || salesHeaderIgst != 0m);

        decimal totalCgst = (usePurchaseHeaderTax ? purchaseHeaderCgst : purchaseDetailCgst)
                          + (useSalesHeaderTax ? salesHeaderCgst : salesDetailCgst);
        decimal totalSgst = (usePurchaseHeaderTax ? purchaseHeaderSgst : purchaseDetailSgst)
                          + (useSalesHeaderTax ? salesHeaderSgst : salesDetailSgst);
        decimal totalIgst = (usePurchaseHeaderTax ? purchaseHeaderIgst : purchaseDetailIgst)
                          + (useSalesHeaderTax ? salesHeaderIgst : salesDetailIgst);

        ParseCsvIfExists(directoryPath, "Stock_Movements.csv", rowCounts, (headers, row) =>
        {
            var map = RaintechHeaderNormalizer.NormalizeHeaders("Stock_Movements.csv", headers);
            AddDistinct(productIds, GetMappedValue(row, map, "ProductID", "ProductId"));
            stockIn += ParseDecimal(GetMappedValue(row, map, "StockIN", "StockIn"));
            stockOut += ParseDecimal(GetMappedValue(row, map, "StockOUT", "StockOut"));
        });

        // Parse preserved exception CSVs verbatim (Exceptions\EXC-*.csv)
        var exceptionsDir = Path.Combine(directoryPath, "Exceptions");
        if (Directory.Exists(exceptionsDir))
        {
            var excFiles = Directory.GetFiles(exceptionsDir, "EXC-*.csv")
                .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase);

            foreach (var excFile in excFiles)
            {
                var excFileName = Path.GetFileName(excFile);
                var count = 0;
                foreach (var row in ReadCsvRows(excFile, out _))
                {
                    count++;
                    var movementId = GetRawValue(row, "MovementID", "MovementId") ?? string.Empty;
                    var productId = GetRawValue(row, "ProductID", "ProductId") ?? string.Empty;
                    var txRef = GetRawValue(row, "TransactionReference", "TxRef", "Reference") ?? string.Empty;
                    var issue = GetRawValue(row, "Issue", "Reason", "Description") ?? string.Empty;

                    AddDistinct(productIds, productId);
                    exceptions.Add(new RaintechExceptionRow(
                        FiscalYear: fiscalYear,
                        SourceFile: excFileName,
                        MovementId: movementId,
                        ProductId: productId,
                        TransactionReference: txRef,
                        Issue: issue,
                        Status: ExternalReferenceStatus.Ambiguous));
                }

                rowCounts[$"Exceptions/{excFileName}"] = count;
            }
        }

        var report = new RaintechFiscalYearReport(
            FiscalYear: fiscalYear,
            ManifestVerified: true,
            FailureReason: null,
            RowCounts: rowCounts,
            DistinctProductIds: productIds.Count,
            DistinctSupplierIds: supplierIds.Count,
            DistinctCustomerIds: customerIds.Count,
            PurchaseDetailsMissingProductName: missingProductNames,
            TotalCgstAmount: totalCgst,
            TotalSgstAmount: totalSgst,
            TotalIgstAmount: totalIgst,
            TotalGrandAmount: totalGrand,
            StockInQuantity: stockIn,
            StockOutQuantity: stockOut,
            StockNetVariance: stockIn - stockOut,
            PurchaseDetailsTotalQty: purchaseQty,
            SalesDetailsTotalQty: salesQty,
            Exceptions: exceptions);

        return (report, productIds, supplierIds, customerIds);
    }

    private static RaintechFiscalYearReport CreateFailedReport(string fiscalYear, string reason) =>
        new(
            FiscalYear: fiscalYear,
            ManifestVerified: false,
            FailureReason: reason,
            RowCounts: new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            DistinctProductIds: 0,
            DistinctSupplierIds: 0,
            DistinctCustomerIds: 0,
            PurchaseDetailsMissingProductName: 0,
            TotalCgstAmount: 0m,
            TotalSgstAmount: 0m,
            TotalIgstAmount: 0m,
            TotalGrandAmount: 0m,
            StockInQuantity: 0m,
            StockOutQuantity: 0m,
            StockNetVariance: 0m,
            PurchaseDetailsTotalQty: 0m,
            SalesDetailsTotalQty: 0m,
            Exceptions: Array.Empty<RaintechExceptionRow>());

    private static void ParseCsvIfExists(
        string directoryPath,
        string fileName,
        IDictionary<string, int> rowCounts,
        Action<IReadOnlyList<string>, IReadOnlyDictionary<string, string>> onRow)
    {
        var fullPath = Path.Combine(directoryPath, fileName);
        if (!File.Exists(fullPath))
            return;

        var rows = ReadCsvRows(fullPath, out var headers);
        rowCounts[fileName] = rows.Count;
        foreach (var row in rows)
        {
            onRow(headers, row);
        }
    }

    private static List<Dictionary<string, string>> ReadCsvRows(string filePath, out string[] headers)
    {
        var text = ReadAllTextReadOnly(filePath);
        var lines = text
            .Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries);

        if (lines.Length == 0)
        {
            headers = [];
            return [];
        }

        headers = SplitCsvLine(lines[0]);
        var rows = new List<Dictionary<string, string>>(Math.Max(0, lines.Length - 1));
        for (var i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
                continue;

            var cols = SplitCsvLine(lines[i]);
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var c = 0; c < headers.Length; c++)
            {
                row[headers[c]] = c < cols.Length ? cols[c] : string.Empty;
            }
            rows.Add(row);
        }

        return rows;
    }

    private static string ReadAllTextReadOnly(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    internal static string[] SplitCsvLine(string line)
    {
        var fields = new List<string>();
        var current = new System.Text.StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];

            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    current.Append(ch);
                }
            }
            else if (ch == '"')
            {
                inQuotes = true;
            }
            else if (ch == ',')
            {
                fields.Add(current.ToString().Trim());
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }

        fields.Add(current.ToString().Trim());
        return fields.ToArray();
    }

    private static bool HasAnyColumn(IReadOnlyDictionary<string, string> row, params string[] columnNames)
    {
        foreach (var col in columnNames)
        {
            if (row.ContainsKey(col))
                return true;
        }

        return false;
    }

    private static string? GetMappedValue(
        IReadOnlyDictionary<string, string> row,
        IReadOnlyDictionary<string, string> headerMap,
        params string[] candidateNames)
    {
        foreach (var candidate in candidateNames)
        {
            if (row.TryGetValue(candidate, out var direct))
                return direct;
        }

        foreach (var (raw, canonical) in headerMap)
        {
            foreach (var candidate in candidateNames)
            {
                if (string.Equals(canonical, candidate, StringComparison.OrdinalIgnoreCase) &&
                    row.TryGetValue(raw, out var val))
                {
                    return val;
                }
            }
        }

        return null;
    }

    private static string? GetRawValue(IReadOnlyDictionary<string, string> row, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (row.TryGetValue(key, out var val))
                return val;
        }

        return null;
    }

    private static void AddDistinct(HashSet<string> target, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            target.Add(value.Trim());
    }

    private static decimal ParseDecimal(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return 0m;

        return decimal.TryParse(value.Trim(), NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : 0m;
    }
}
