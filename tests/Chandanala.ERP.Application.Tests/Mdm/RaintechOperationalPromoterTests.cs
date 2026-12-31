using System.Text;
using Chandanala.ERP.Application.Mdm;
using Chandanala.ERP.Domain.Mdm;
using ChandanalaCore.Inventory;

namespace Chandanala.ERP.Application.Tests.Mdm;

public sealed class RaintechOperationalPromoterTests
{
    private static readonly DateTimeOffset FixedUtc = new(2026, 12, 31, 4, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Promote_TrimsWhitespace_CrossRefsMissingProductNames_AndClearsInvertedMfgDates()
    {
        var root = CreateTempDir("rt-promote-main");
        try
        {
            var fy22 = Path.Combine(root, "FY2022-23");
            var fy23 = Path.Combine(root, "FY2023-24");
            Directory.CreateDirectory(fy22);
            Directory.CreateDirectory(fy23);

            // FY2022-23: padded invoice number, missing ProductName, inverted MfgDate > ExpiryDate
            WriteFile(fy22, "Purchases.csv",
                "\"ST_ID\",\"InvoiceNo\",\"Date\",\"SupplierID\",\"SupplierInvoiceDate\",\"CGST\",\"SGST\",\"IGST\",\"SubTotal\",\"GrandTotal\"\n" +
                "\"1304\",\"PINV-1304-2022/25             \",\"7/1/2022 12:00:00 AM\",\" 26 \",\"7/1/2022 12:00:00 AM\",\"33.75\",\"33.75\",\"0.00\",\"562.50\",\"630.00\"\n");
            WriteFile(fy22, "Purchase_Details.csv",
                "\"SP_ID\",\"StockID\",\"ProductID\",\"BatchNo\",\"Qty\",\"FreeQty\",\"MRP\",\"Price\",\"CGSTPer\",\"SGSTPer\",\"IGSTPer\",\"DiscountPer\",\"SalesRate\",\"TotalAmount\",\"MfgDate\",\"ExpiryDate\",\"PInv\"\n" +
                "\"6098\",\"1304\",\"490\",\" 4876500 \",\"2.00\",\"1.00\",\"675.00\",\"562.50\",\"6.00\",\"6.00\",\"0.00\",\"0.00\",\"675.00\",\"630.00\",\"12/8/2024 12:00:00 AM\",\"12/31/2023 12:00:00 AM\",\"PINV-1304-2022/25\"\n" +
                "\"6099\",\"1304\",\"999\",\"B-999\",\"1.00\",\"0.00\",\"100.00\",\"80.00\",\"6.00\",\"6.00\",\"0.00\",\"0.00\",\"95.00\",\"89.60\",\"\",\"12/31/2025 12:00:00 AM\",\"PINV-1304-2022/25\"\n");

            // FY2023-24 supplies ProductName for ProductID 490 (but not 999)
            WriteFile(fy23, "Purchases.csv",
                "\"ST_ID\",\"InvoiceNo\",\"Date\",\"SupplierID\",\"GrandTotal\"\n");
            WriteFile(fy23, "Purchase_Details.csv",
                "\"ProductID\",\"ProductName\",\"BatchNo\",\"Qty\",\"FreeQty\",\"ExpiryDate\"\n" +
                "\"490\",\"Dolo 650 Strip\",\"B-23\",\"5\",\"0\",\"12/31/2026 12:00:00 AM\"\n");

            var store = new InMemoryRaintechOperationalPromotionStore();
            var promoter = new RaintechOperationalPromoter(store);

            var summary = promoter.Promote(new RaintechPromotionRequest(
                FiscalYearDirectories: [(fy22, "FY2022-23"), (fy23, "FY2023-24")],
                DryRun: false,
                TimestampUtc: FixedUtc));

            Assert.Equal(1, summary.SuppliersInserted);
            Assert.Equal(2, summary.MedicinesInserted);
            Assert.Equal(1, summary.CrossFyNamesResolved);
            Assert.Equal(1, summary.MissingNameFallbacks);
            Assert.Equal(1, summary.PurchasesInserted);
            Assert.Equal(2, summary.PurchaseItemsInserted);
            Assert.Equal(1, summary.InvertedMfgDatesCleared);
            Assert.Equal(2, summary.BatchesCreatedOrUpdated);
            Assert.Equal(2, summary.StockLedgerEntriesInserted);

            // Trimmed supplier & purchase keys
            var sup = Assert.Single(store.Suppliers);
            Assert.Equal("RT-SUP-26", sup.SupplierCode);
            var pur = Assert.Single(store.Purchases);
            Assert.Equal("PINV-1304-2022/25", pur.InvoiceNumber);
            Assert.Equal("RT-2223-1304", pur.PurchaseNumber);

            // Cross-FY resolved name & fallback name; optional fields left null
            var med490 = store.Medicines.Single(m => m.MedicineCode == "RT-490");
            Assert.Equal("Dolo 650 Strip", med490.BrandName);
            Assert.Null(med490.HsnCode);
            Assert.Null(med490.ManufacturerName);
            Assert.Null(med490.PackSize);

            var med999 = store.Medicines.Single(m => m.MedicineCode == "RT-999");
            Assert.Equal("RAINTECH-PRODUCT-999", med999.BrandName);
            Assert.True(med999.MissingProductNameFallback);

            // Inverted MfgDate cleared without aborting; warning recorded
            var invertedItem = store.PurchaseItems.Single(i => i.ExternalProductId == "490");
            Assert.Equal("4876500", invertedItem.BatchNumber);
            Assert.Null(invertedItem.ManufactureDate);
            Assert.Null(invertedItem.Ptr);
            Assert.Null(invertedItem.Pts);
            Assert.True(invertedItem.HadInvertedMfgDate);
            Assert.Contains(store.Exceptions, e =>
                e.ExceptionCode == RaintechOperationalPromoter.InvertedMfgDateExceptionCode &&
                e.Status == ExternalReferenceStatus.PendingReview);

            // Append-only StockLedgerEntries use PurchaseStrip and Qty + FreeQty
            var sle490 = store.LedgerEntries.Single(e => e.ProductId == med490.Id);
            Assert.Equal(StockMovementType.PurchaseStrip, sle490.Type);
            Assert.Equal(1, sle490.TabletsPerStrip);
            Assert.Equal(3, sle490.DeltaTablets); // 2 + 1 free
            Assert.Equal("RT-2223-1304", sle490.ReferenceDocNo);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Promote_AmbiguousProductFromExceptionCsv_IsQuarantinedAndRerunIsIdempotent()
    {
        var root = CreateTempDir("rt-promote-quarantine");
        try
        {
            var fy24 = Path.Combine(root, "FY2024-25");
            var excDir = Path.Combine(fy24, "Exceptions");
            Directory.CreateDirectory(excDir);

            WriteFile(fy24, "Purchases.csv",
                "\"ST_ID\",\"InvoiceNo\",\"Date\",\"SupplierID\",\"GrandTotal\"\n" +
                "\"1403\",\"PINV-1403-2022/25\",\"2024-12-13\",\"12\",\"500.00\"\n");
            WriteFile(fy24, "Purchase_Details.csv",
                "\"InvoiceNo\",\"ProductID\",\"ProductName\",\"BatchNo\",\"Qty\",\"FreeQty\",\"MRP\",\"Price\",\"SalesRate\",\"TotalAmount\",\"ExpiryDate\"\n" +
                "\"PINV-1403-2022/25\",\"1098\",\"APTAMIL PREMIUM -1\",\"B-1098\",\"1\",\"0\",\"500\",\"450\",\"495\",\"500\",\"2026-12-31\"\n" +
                "\"PINV-1403-2022/25\",\"2001\",\"Safe Product\",\"B-2001\",\"4\",\"1\",\"100\",\"80\",\"95\",\"400\",\"2026-12-31\"\n");
            WriteFile(excDir, "EXC-FY2425-001.csv",
                "\"MovementID\",\"ProductID\",\"Issue\"\n" +
                "\"5823\",\"1098\",\"Duplicate movement\"\n");

            var store = new InMemoryRaintechOperationalPromotionStore();
            var promoter = new RaintechOperationalPromoter(store);
            var req = new RaintechPromotionRequest([(fy24, "FY2024-25")], DryRun: false, TimestampUtc: FixedUtc);

            var first = promoter.Promote(req);
            var second = promoter.Promote(req);

            // ProductID 1098 is flagged ambiguous and quarantined from Batches & StockLedgerEntries
            Assert.Equal(1, first.QuarantinedAmbiguousLines);
            Assert.True(store.Medicines.Single(m => m.MedicineCode == "RT-1098").IsAmbiguous);
            Assert.Single(store.Batches);
            Assert.Single(store.LedgerEntries);

            // Re-run inserts zero duplicates across every table
            Assert.Equal(0, second.SuppliersInserted);
            Assert.Equal(0, second.MedicinesInserted);
            Assert.Equal(0, second.PurchasesInserted);
            Assert.Equal(0, second.PurchaseItemsInserted);
            Assert.Equal(0, second.BatchesCreatedOrUpdated);
            Assert.Equal(0, second.StockLedgerEntriesInserted);
            Assert.Equal(1, second.PurchasesSkipped);
            Assert.Equal(1, second.SuppliersSkipped);
            Assert.Equal(2, second.MedicinesSkipped);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTempDir(string prefix)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"{prefix}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void WriteFile(string directory, string name, string content)
    {
        File.WriteAllText(Path.Combine(directory, name), content, new UTF8Encoding(false));
    }
}
