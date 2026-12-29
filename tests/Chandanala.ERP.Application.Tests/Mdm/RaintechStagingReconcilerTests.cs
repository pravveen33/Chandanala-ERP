using System.Text;
using Chandanala.ERP.Application.Mdm;
using Chandanala.ERP.Domain.Mdm;

namespace Chandanala.ERP.Application.Tests.Mdm;

public sealed class RaintechStagingReconcilerTests
{
    [Fact]
    public void ReconcileRootDirectory_MixedFiscalYearVariants_ProducesExactTotalsAndPreservesExceptions()
    {
        var root = Path.Combine(Path.GetTempPath(), $"raintech-rec-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            // FY2022-23 (Variant A manifest + PInv without ProductName)
            var fy22 = Path.Combine(root, "FY2022-23");
            Directory.CreateDirectory(fy22);
            WriteFile(fy22, "Purchases.csv", "Date,SupplierID,CGSTAmt,SGSTAmt,IGSTAmt,GrandTotal\n2022-05-01,SUP-1,6.00,6.00,0.00,112.00\n");
            WriteFile(fy22, "Purchase_Details.csv", "PInv,ProductID,Qty,FreeQty\nP-1,PRD-1,10,2\n");
            WriteFile(fy22, "Stock_Movements.csv", "ProductID,StockIN,StockOUT\nPRD-1,12,0\n");
            WriteManifest(fy22, variantB: false);

            // FY2024-25 (Variant B manifest + Margin + Exceptions\EXC-FY2425-001.csv)
            var fy24 = Path.Combine(root, "FY2024-25");
            var fy24Exc = Path.Combine(fy24, "Exceptions");
            Directory.CreateDirectory(fy24Exc);
            WriteFile(fy24, "Sales.csv", "Customer_ID,CGSTAmt,SGSTAmt,IGSTAmt,GrandTotal\nCUS-1,0.00,0.00,18.00,118.00\n");
            WriteFile(fy24, "Sales_Details.csv", "InvoiceNo,ProductID,Qty,FreeQty,Margin\nS-1,PRD-1,5,1,12.50\n");
            WriteFile(fy24, "Stock_Movements.csv", "ProductID,StockIN,StockOUT\nPRD-1,0,6\n");
            WriteFile(fy24Exc, "EXC-FY2425-001.csv",
                "MovementID,ProductID,TransactionReference,Issue\n" +
                "5823,PRD-1,INV-2425-99,Duplicate movement\n" +
                "5824,PRD-1,INV-2425-99,Duplicate movement\n");
            WriteManifest(fy24, variantB: true);

            // FY2025-26 (Variant B manifest + OSRate/SInv/AltQty/AltUnit)
            var fy25 = Path.Combine(root, "FY2025-26");
            Directory.CreateDirectory(fy25);
            WriteFile(fy25, "Purchases.csv", "PurchaseDate,SupplierID,CGSTAmt,SGSTAmt,IGSTAmt,GrandTotal\n2025-04-10,SUP-2,2.50,2.50,0.00,55.00\n");
            WriteFile(fy25, "Purchase_Details.csv", "InvoiceNo,ProductName,ProductID,Qty,FreeQty\nP-2,Dolo 650,PRD-2,20,0\n");
            WriteFile(fy25, "Sales_Details.csv", "SInv,ProductID,Qty,FreeQty,OSRate,AltQty,AltUnit\nS-2,PRD-2,4,0,10.00,40,TAB\n");
            WriteFile(fy25, "Stock_Movements.csv", "ProductID,StockIN,StockOUT\nPRD-2,20,4\n");
            WriteManifest(fy25, variantB: true);

            var report = RaintechStagingReconciler.ReconcileRootDirectory(root);

            Assert.Equal(3, report.FiscalYears.Count);
            Assert.All(report.FiscalYears, fy => Assert.True(fy.ManifestVerified));

            Assert.Equal(2, report.TotalDistinctProductIds);
            Assert.Equal(2, report.TotalDistinctSupplierIds);
            Assert.Equal(1, report.TotalDistinctCustomerIds);
            Assert.Equal(1, report.TotalPurchaseDetailsMissingProductName);

            Assert.Equal(8.50m, report.GrandTotalCgstAmount);
            Assert.Equal(8.50m, report.GrandTotalSgstAmount);
            Assert.Equal(18.00m, report.GrandTotalIgstAmount);
            Assert.Equal(285.00m, report.GrandTotalAmount);

            Assert.Equal(32m, report.GrandStockInQuantity);
            Assert.Equal(10m, report.GrandStockOutQuantity);
            Assert.Equal(22m, report.GrandStockNetVariance);
            Assert.Equal(32m, report.GrandPurchaseDetailsTotalQty);
            Assert.Equal(10m, report.GrandSalesDetailsTotalQty);
            Assert.Equal(0m, report.GrandMovementVsDocumentVariance);

            // Exception rows 5823 and 5824 preserved verbatim with Ambiguous status
            Assert.Equal(2, report.AllExceptions.Count);
            Assert.All(report.AllExceptions, e => Assert.Equal(ExternalReferenceStatus.Ambiguous, e.Status));
            Assert.Contains(report.AllExceptions, e => e.MovementId == "5823" && e.TransactionReference == "INV-2425-99");
            Assert.Contains(report.AllExceptions, e => e.MovementId == "5824" && e.TransactionReference == "INV-2425-99");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ReconcileFiscalYearDirectory_TamperedCsv_FailsManifestGateBeforeParsing()
    {
        var fyDir = Path.Combine(Path.GetTempPath(), $"raintech-tamper-{Guid.NewGuid():N}");
        Directory.CreateDirectory(fyDir);

        try
        {
            WriteFile(fyDir, "Purchases.csv", "Date,SupplierID,GrandTotal\n2024-04-01,SUP-1,100.00\n");
            WriteManifest(fyDir, variantB: true);

            // Tamper with the CSV after manifest generation
            WriteFile(fyDir, "Purchases.csv", "Date,SupplierID,GrandTotal\n2024-04-01,SUP-1,999999.00\n");

            var report = RaintechStagingReconciler.ReconcileFiscalYearDirectory(fyDir, "FY2024-25");

            Assert.False(report.ManifestVerified);
            Assert.Contains("Mismatch", report.FailureReason, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0m, report.TotalGrandAmount);
            Assert.Empty(report.RowCounts);
        }
        finally
        {
            Directory.Delete(fyDir, recursive: true);
        }
    }

    [Fact]
    public void ReconcileFiscalYearDirectory_QuotedIssueWithCommasAndEscapedQuotes_PreservesVerbatimAndAggregatesGstVariants()
    {
        var root = Path.Combine(Path.GetTempPath(), $"raintech-rfc4180-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            // FY2024-25 style: header uses CGST/SGST/IGST; detail also has CGSTAmt/SGSTAmt/IGSTAmt (must NOT double-count!)
            var fy24 = Path.Combine(root, "FY2024-25");
            var fy24Exc = Path.Combine(fy24, "Exceptions");
            Directory.CreateDirectory(fy24Exc);
            WriteFile(fy24, "Purchases.csv",
                "\"InvoiceNo\",\"SupplierID\",\"CGST\",\"SGST\",\"IGST\",\"GrandTotal\"\n" +
                "\"P-1\",\"SUP-1\",\"12.50\",\"12.50\",\"0.00\",\"225.00\"\n");
            WriteFile(fy24, "Purchase_Details.csv",
                "\"InvoiceNo\",\"ProductID\",\"ProductName\",\"Qty\",\"FreeQty\",\"CGSTAmt\",\"SGSTAmt\",\"IGSTAmt\"\n" +
                "\"P-1\",\"PRD-1\",\"Dolo 650\",10,0,\"12.50\",\"12.50\",\"0.00\"\n");
            WriteFile(fy24, "Sales.csv",
                "\"InvoiceNo\",\"Customer_ID\",\"CGST\",\"SGST\",\"IGST\",\"GrandTotal\"\n" +
                "\"S-1\",\"CUS-1\",\"0.00\",\"0.00\",\"18.00\",\"118.00\"\n");
            WriteFile(fy24, "Sales_Details.csv",
                "\"InvoiceNo\",\"ProductID\",\"Qty\",\"FreeQty\",\"CGSTAmt\",\"SGSTAmt\",\"IGSTAmt\"\n" +
                "\"S-1\",\"PRD-1\",5,0,\"0.00\",\"0.00\",\"18.00\"\n");
            WriteFile(fy24Exc, "EXC-FY2425-001.csv",
                "\"MovementID\",\"ProductID\",\"TransactionReference\",\"Issue\"\n" +
                "\"5824\",\"1098\",\"PINV-1403-2022/25\",\"Duplicate-looking movement record with same product, \"\"qty\"\", and date\"\n");
            WriteManifest(fy24, variantB: true);

            // FY2025-26 style: 5-col trimmed header (no GST columns) -> falls back to detail CGSTAmt/SGSTAmt/IGSTAmt
            var fy25 = Path.Combine(root, "FY2025-26");
            Directory.CreateDirectory(fy25);
            WriteFile(fy25, "Purchases.csv",
                "\"ST_ID\",\"InvoiceNo\",\"PurchaseDate\",\"SupplierID\",\"GrandTotal\"\n" +
                "\"1\",\"P-2\",\"2025-04-01\",\"SUP-2\",\"112.00\"\n");
            WriteFile(fy25, "Purchase_Details.csv",
                "\"InvoiceNo\",\"ProductID\",\"ProductName\",\"Qty\",\"FreeQty\",\"CGSTAmt\",\"SGSTAmt\",\"IGSTAmt\"\n" +
                "\"P-2\",\"PRD-2\",\"Pan 40\",10,0,\"6.00\",\"6.00\",\"0.00\"\n");
            WriteFile(fy25, "Sales.csv",
                "\"Inv_ID\",\"InvoiceNo\",\"InvoiceDate\",\"Customer_ID\",\"GrandTotal\"\n" +
                "\"1\",\"S-2\",\"2025-04-02\",\"CUS-2\",\"59.00\"\n");
            WriteFile(fy25, "Sales_Details.csv",
                "\"InvoiceNo\",\"ProductID\",\"Qty\",\"FreeQty\",\"CGSTAmt\",\"SGSTAmt\",\"IGSTAmt\"\n" +
                "\"S-2\",\"PRD-2\",2,0,\"0.00\",\"0.00\",\"9.00\"\n");
            WriteManifest(fy25, variantB: true);

            var report = RaintechStagingReconciler.ReconcileRootDirectory(root);

            var fy24Report = report.FiscalYears.Single(f => f.FiscalYear == "FY2024-25");
            Assert.Equal(12.50m, fy24Report.TotalCgstAmount);
            Assert.Equal(12.50m, fy24Report.TotalSgstAmount);
            Assert.Equal(18.00m, fy24Report.TotalIgstAmount);

            var exc = Assert.Single(fy24Report.Exceptions);
            Assert.Equal("5824", exc.MovementId);
            Assert.Equal(ExternalReferenceStatus.Ambiguous, exc.Status);
            Assert.Equal("Duplicate-looking movement record with same product, \"qty\", and date", exc.Issue);

            var fy25Report = report.FiscalYears.Single(f => f.FiscalYear == "FY2025-26");
            Assert.Equal(6.00m, fy25Report.TotalCgstAmount);
            Assert.Equal(6.00m, fy25Report.TotalSgstAmount);
            Assert.Equal(9.00m, fy25Report.TotalIgstAmount);

            Assert.Equal(18.50m, report.GrandTotalCgstAmount);
            Assert.Equal(18.50m, report.GrandTotalSgstAmount);
            Assert.Equal(27.00m, report.GrandTotalIgstAmount);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ReconcileFiscalYearDirectory_HeaderWithAllZeroOrBlankGst_FallsBackToDetailGstWithoutDoubleCounting()
    {
        var fyDir = Path.Combine(Path.GetTempPath(), $"raintech-zero-hdr-gst-{Guid.NewGuid():N}");
        Directory.CreateDirectory(fyDir);

        try
        {
            WriteFile(fyDir, "Purchases.csv",
                "\"InvoiceNo\",\"SupplierID\",\"CGST\",\"SGST\",\"IGST\",\"GrandTotal\"\n" +
                "\"P-1\",\"SUP-1\",\"0.00\",\"\",\"0.00\",\"225.00\"\n");
            WriteFile(fyDir, "Purchase_Details.csv",
                "\"InvoiceNo\",\"ProductID\",\"ProductName\",\"Qty\",\"FreeQty\",\"CGSTAmt\",\"SGSTAmt\",\"IGSTAmt\"\n" +
                "\"P-1\",\"PRD-1\",\"Dolo 650\",10,0,\"12.50\",\"12.50\",\"0.00\"\n");
            WriteFile(fyDir, "Sales.csv",
                "\"InvoiceNo\",\"Customer_ID\",\"CGST\",\"SGST\",\"IGST\",\"GrandTotal\"\n" +
                "\"S-1\",\"CUS-1\",\"\",\"0.00\",\"0.00\",\"118.00\"\n");
            WriteFile(fyDir, "Sales_Details.csv",
                "\"InvoiceNo\",\"ProductID\",\"Qty\",\"FreeQty\",\"CGSTAmt\",\"SGSTAmt\",\"IGSTAmt\"\n" +
                "\"S-1\",\"PRD-1\",5,0,\"0.00\",\"0.00\",\"18.00\"\n");
            WriteManifest(fyDir, variantB: true);

            var report = RaintechStagingReconciler.ReconcileFiscalYearDirectory(fyDir, "FY2024-25");

            Assert.True(report.ManifestVerified);
            Assert.Equal(12.50m, report.TotalCgstAmount);
            Assert.Equal(12.50m, report.TotalSgstAmount);
            Assert.Equal(18.00m, report.TotalIgstAmount);
        }
        finally
        {
            Directory.Delete(fyDir, recursive: true);
        }
    }

    private static void WriteFile(string directory, string name, string content)
    {
        File.WriteAllText(Path.Combine(directory, name), content, new UTF8Encoding(false));
    }

    private static void WriteManifest(string directory, bool variantB)
    {
        var sb = new StringBuilder();
        sb.AppendLine(variantB ? "File,Bytes,SHA256" : "FileName,Length,SHA256");

        foreach (var file in Directory.GetFiles(directory, "*.csv").OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
        {
            var name = Path.GetFileName(file);
            if (string.Equals(name, RaintechStagingReconciler.ManifestFileName, StringComparison.OrdinalIgnoreCase))
                continue;

            var info = new FileInfo(file);
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            var hash = RaintechManifestVerifier.ComputeSha256Hex(stream);
            sb.AppendLine($"{name},{info.Length},{hash}");
        }

        File.WriteAllText(Path.Combine(directory, RaintechStagingReconciler.ManifestFileName), sb.ToString(), new UTF8Encoding(false));
    }
}
