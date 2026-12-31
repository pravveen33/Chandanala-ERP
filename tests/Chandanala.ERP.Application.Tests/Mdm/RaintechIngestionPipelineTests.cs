using System.Text;
using Chandanala.ERP.Application.Mdm;
using Chandanala.ERP.Domain.Mdm;

namespace Chandanala.ERP.Application.Tests.Mdm;

public sealed class RaintechIngestionPipelineTests
{
    private static readonly DateTimeOffset FixedUtc = new(2026, 12, 29, 3, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Execute_ValidStagingBatch_RunsStagesInOrderAndProducesSummary()
    {
        var fyDir = CreateTempDir("raintech-pipe-ok");
        try
        {
            WriteFile(fyDir, "Purchases.csv",
                "Date,InvoiceNo,SupplierID,CGSTAmt,SGSTAmt,IGSTAmt,GrandTotal\n" +
                "2024-04-01,P-100,SUP-1,6.00,6.00,0.00,112.00\n");
            WriteFile(fyDir, "Purchase_Details.csv",
                "InvoiceNo,ProductName,ProductID,Qty,FreeQty\n" +
                "P-100,Paracetamol,PRD-1,10,0\n");
            WriteFile(fyDir, "Sales.csv",
                "InvoiceNo,Customer_ID,CGSTAmt,SGSTAmt,IGSTAmt,GrandTotal\n" +
                "S-100,CUS-1,0.00,0.00,9.00,59.00\n");
            WriteFile(fyDir, "Sales_Details.csv",
                "InvoiceNo,ProductID,Qty,FreeQty,Margin\n" +
                "S-100,PRD-1,4,0,10.00\n");
            WriteFile(fyDir, "Stock_Movements.csv",
                "ProductID,StockIN,StockOUT\n" +
                "PRD-1,10,4\n");
            WriteManifest(fyDir, variantB: true);

            var store = new InMemoryMdmIngestionStateStore();
            var pipeline = new RaintechIngestionPipeline(store);

            var result = pipeline.Execute(new RaintechIngestionRequest(
                StagingDirectoryPath: fyDir,
                FiscalYearLabel: "FY2024-25",
                TimestampUtc: FixedUtc));

            Assert.True(result.ManifestVerified);
            Assert.False(result.ShortCircuited);
            Assert.Null(result.FailureReason);
            Assert.Equal(
                [
                    RaintechIngestionPipeline.StageManifestVerification,
                    RaintechIngestionPipeline.StageHeaderNormalization,
                    RaintechIngestionPipeline.StageStagingReconciliation,
                    RaintechIngestionPipeline.StageExternalReferenceMapping,
                    RaintechIngestionPipeline.StageExceptionReporting
                ],
                result.ExecutionStages);

            Assert.NotNull(result.ReconciliationReport);
            Assert.Equal(5, result.TotalProcessed);
            Assert.Equal(5, result.MatchedCount); // SUP-1, CUS-1, P-100, S-100, PRD-1
            Assert.Equal(0, result.MismatchedCount);
            Assert.Equal(0, result.SkippedDuplicateCount);
            Assert.Empty(result.Exceptions);
            Assert.All(result.CreatedReferences, r => Assert.Equal(ExternalReferenceStatus.Verified, r.Status));
        }
        finally
        {
            Directory.Delete(fyDir, recursive: true);
        }
    }

    [Fact]
    public void Execute_WithKnownExceptionRowsAndVariance_EmitsTypedExceptionsWithoutHaltingValidRecords()
    {
        var fyDir = CreateTempDir("raintech-pipe-exc");
        try
        {
            var excDir = Path.Combine(fyDir, "Exceptions");
            Directory.CreateDirectory(excDir);

            WriteFile(fyDir, "Purchases.csv",
                "Date,InvoiceNo,SupplierID,CGSTAmt,SGSTAmt,IGSTAmt,GrandTotal\n" +
                "2024-05-01,P-200,SUP-2,0.00,0.00,0.00,100.00\n");
            WriteFile(fyDir, "Purchase_Details.csv",
                "PInv,ProductID,Qty,FreeQty\n" +
                "P-200,PRD-GOOD,10,0\n" +
                "P-200,PRD-EXC,5,0\n");
            WriteFile(fyDir, "Stock_Movements.csv",
                "ProductID,StockIN,StockOUT\n" +
                "PRD-GOOD,10,0\n" +
                "PRD-EXC,3,0\n"); // intentional -2 variance vs document qty (15)
            WriteFile(excDir, "EXC-FY2425-001.csv",
                "MovementID,ProductID,TransactionReference,Issue\n" +
                "5823,PRD-EXC,INV-2425-99,Duplicate movement\n" +
                "5824,PRD-EXC,INV-2425-99,Duplicate movement\n");
            WriteManifest(fyDir, variantB: true);

            var store = new InMemoryMdmIngestionStateStore();
            var pipeline = new RaintechIngestionPipeline(store);

            var result = pipeline.Execute(new RaintechIngestionRequest(
                StagingDirectoryPath: fyDir,
                FiscalYearLabel: "FY2024-25",
                BatchId: "BATCH-EXC-01",
                TimestampUtc: FixedUtc));

            Assert.True(result.ManifestVerified);
            Assert.False(result.ShortCircuited);

            // Valid references still complete as Verified; PRD-EXC routed to Ambiguous
            var refs = store.GetExternalReferences();
            Assert.Contains(refs, r => r.EntityType == ExternalEntityType.Product && r.ExternalId == "PRD-GOOD" && r.Status == ExternalReferenceStatus.Verified);
            Assert.Contains(refs, r => r.EntityType == ExternalEntityType.Supplier && r.ExternalId == "SUP-2" && r.Status == ExternalReferenceStatus.Verified);
            Assert.Contains(refs, r => r.EntityType == ExternalEntityType.Product && r.ExternalId == "PRD-EXC" && r.Status == ExternalReferenceStatus.Ambiguous);

            // Typed exception entries recorded explicitly: 2x EXC-FY2425-001 + missing ProductName + stock variance
            Assert.Equal(4, result.MismatchedCount);
            Assert.Contains(result.Exceptions, e =>
                e.ExceptionCode == "EXC-FY2425-001" &&
                e.Severity == ReconciliationExceptionSeverity.Warning &&
                e.Status == ExternalReferenceStatus.Ambiguous &&
                e.NormalizedKey.Contains("5823", StringComparison.OrdinalIgnoreCase) &&
                e.RecordedAtUtc == FixedUtc);
            Assert.Contains(result.Exceptions, e =>
                e.ExceptionCode == "EXC-FY2425-001" &&
                e.NormalizedKey.Contains("5824", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(result.Exceptions, e =>
                e.ExceptionCode == "EXC-MISSING-PRODUCT-NAME" &&
                e.EntityType == ExternalEntityType.PurchaseLine &&
                e.Status == ExternalReferenceStatus.PendingReview);
            Assert.Contains(result.Exceptions, e =>
                e.ExceptionCode == "EXC-STOCK-VARIANCE" &&
                e.Severity == ReconciliationExceptionSeverity.Error &&
                e.Status == ExternalReferenceStatus.PendingReview);
        }
        finally
        {
            Directory.Delete(fyDir, recursive: true);
        }
    }

    [Fact]
    public void Execute_ReingestingSameBatch_IsIdempotentAndDoesNotDuplicateReferencesOrExceptions()
    {
        var fyDir = CreateTempDir("raintech-pipe-idem");
        try
        {
            var excDir = Path.Combine(fyDir, "Exceptions");
            Directory.CreateDirectory(excDir);

            WriteFile(fyDir, "Purchases.csv",
                "Date,InvoiceNo,SupplierID,GrandTotal\n" +
                "2024-06-01,P-300,SUP-3,250.00\n");
            WriteFile(fyDir, "Purchase_Details.csv",
                "InvoiceNo,ProductName,ProductID,Qty,FreeQty\n" +
                "P-300,Azithral 500,PRD-3,10,0\n");
            WriteFile(fyDir, "Stock_Movements.csv",
                "ProductID,StockIN,StockOUT\n" +
                "PRD-3,10,0\n");
            WriteFile(excDir, "EXC-FY2425-001.csv",
                "MovementID,ProductID,TransactionReference,Issue\n" +
                "9001,PRD-3,INV-9001,Review required\n");
            WriteManifest(fyDir, variantB: true);

            var store = new InMemoryMdmIngestionStateStore();
            var pipeline = new RaintechIngestionPipeline(store);
            var req = new RaintechIngestionRequest(fyDir, "FY2024-25", TimestampUtc: FixedUtc);

            var first = pipeline.Execute(req);
            var refCountAfterFirst = store.GetExternalReferences().Count;
            var excCountAfterFirst = store.GetExceptions().Count;

            var second = pipeline.Execute(req);

            Assert.Equal(first.BatchId, second.BatchId);
            Assert.Equal(refCountAfterFirst, store.GetExternalReferences().Count);
            Assert.Equal(excCountAfterFirst, store.GetExceptions().Count);
            Assert.Empty(second.CreatedReferences);
            Assert.Empty(second.Exceptions);
            Assert.Equal(refCountAfterFirst + excCountAfterFirst, second.SkippedDuplicateCount);
        }
        finally
        {
            Directory.Delete(fyDir, recursive: true);
        }
    }

    [Fact]
    public void Execute_FailedManifestVerification_ShortCircuitsBeforeNormalizationAndReconciliation()
    {
        var fyDir = CreateTempDir("raintech-pipe-bad-manifest");
        try
        {
            WriteFile(fyDir, "Purchases.csv", "Date,InvoiceNo,SupplierID,GrandTotal\n2024-04-01,P-1,SUP-1,100.00\n");
            WriteManifest(fyDir, variantB: true);

            // Tamper with CSV after manifest was written
            WriteFile(fyDir, "Purchases.csv", "Date,InvoiceNo,SupplierID,GrandTotal\n2024-04-01,P-1,SUP-1,999999.00\n");

            var store = new InMemoryMdmIngestionStateStore();
            var pipeline = new RaintechIngestionPipeline(store);

            var result = pipeline.Execute(new RaintechIngestionRequest(
                StagingDirectoryPath: fyDir,
                FiscalYearLabel: "FY2024-25",
                TimestampUtc: FixedUtc));

            Assert.False(result.ManifestVerified);
            Assert.True(result.ShortCircuited);
            Assert.Null(result.ReconciliationReport);
            Assert.Equal(
                [
                    RaintechIngestionPipeline.StageManifestVerification,
                    RaintechIngestionPipeline.StageExceptionReporting
                ],
                result.ExecutionStages);
            Assert.Equal(0, result.TotalProcessed);
            Assert.Equal(0, result.MatchedCount);
            Assert.Empty(store.GetExternalReferences());

            var exc = Assert.Single(result.Exceptions);
            Assert.Equal("EXC-MANIFEST-HASH-MISMATCH", exc.ExceptionCode);
            Assert.Equal(ReconciliationExceptionSeverity.Critical, exc.Severity);
            Assert.Equal(ExternalReferenceStatus.Rejected, exc.Status);
        }
        finally
        {
            Directory.Delete(fyDir, recursive: true);
        }
    }

    [Fact]
    public void Execute_BomPrefixedManifestHeader_VerifiesAndParsesCleanly()
    {
        var fyDir = CreateTempDir("raintech-pipe-bom-manifest");
        try
        {
            WriteFile(fyDir, "Purchases.csv",
                "Date,InvoiceNo,SupplierID,GrandTotal\n" +
                "2024-04-01,P-10,SUP-10,150.00\n");
            WriteFile(fyDir, "Purchase_Details.csv",
                "InvoiceNo,ProductName,ProductID,Qty,FreeQty\n" +
                "P-10,Dolo 650,PRD-10,5,0\n");
            WriteFile(fyDir, "Stock_Movements.csv",
                "ProductID,StockIN,StockOUT\n" +
                "PRD-10,5,0\n");

            var sb = new StringBuilder();
            sb.AppendLine("\uFEFF\"FileName\",\"Length\",\"SHA256\"");
            foreach (var file in Directory.GetFiles(fyDir, "*.csv").OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
            {
                var name = Path.GetFileName(file);
                var info = new FileInfo(file);
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
                var hash = RaintechManifestVerifier.ComputeSha256Hex(stream);
                sb.AppendLine($"\"{name}\",\"{info.Length}\",\"{hash}\"");
            }

            File.WriteAllText(
                Path.Combine(fyDir, RaintechStagingReconciler.ManifestFileName),
                sb.ToString(),
                new UTF8Encoding(false));

            var store = new InMemoryMdmIngestionStateStore();
            var pipeline = new RaintechIngestionPipeline(store);

            var result = pipeline.Execute(new RaintechIngestionRequest(
                StagingDirectoryPath: fyDir,
                FiscalYearLabel: "FY2022-23",
                TimestampUtc: FixedUtc));

            Assert.True(result.ManifestVerified);
            Assert.False(result.ShortCircuited);
            Assert.Null(result.FailureReason);
            Assert.Equal(3, result.TotalProcessed);
            Assert.Equal(3, result.MatchedCount);
            Assert.Empty(result.Exceptions);
        }
        finally
        {
            Directory.Delete(fyDir, recursive: true);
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
