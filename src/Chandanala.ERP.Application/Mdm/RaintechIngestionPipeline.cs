using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Chandanala.ERP.Domain.Mdm;

namespace Chandanala.ERP.Application.Mdm;

public enum ReconciliationExceptionSeverity
{
    Info = 1,
    Warning = 2,
    Error = 3,
    Critical = 4
}

public sealed record ReconciliationExceptionEntry(
    string BatchId,
    string SourceFiscalYear,
    string SourceFile,
    ExternalEntityType EntityType,
    string NormalizedKey,
    string ExceptionCode,
    string Reason,
    ReconciliationExceptionSeverity Severity,
    ExternalReferenceStatus Status,
    DateTimeOffset RecordedAtUtc);

public sealed record RaintechIngestionRequest(
    string StagingDirectoryPath,
    string FiscalYearLabel,
    string? BatchId = null,
    DateTimeOffset? TimestampUtc = null);

public sealed record RaintechIngestionSummary(
    string BatchId,
    string FiscalYear,
    bool ManifestVerified,
    bool ShortCircuited,
    string? FailureReason,
    int TotalProcessed,
    int MatchedCount,
    int MismatchedCount,
    int SkippedDuplicateCount,
    IReadOnlyList<string> ExecutionStages,
    RaintechFiscalYearReport? ReconciliationReport,
    IReadOnlyList<ExternalEntityReference> CreatedReferences,
    IReadOnlyList<ReconciliationExceptionEntry> Exceptions);

/// <summary>
/// Idempotent state store for MDM ingestion external references and reconciliation exceptions.
/// </summary>
public interface IMdmIngestionStateStore
{
    bool TryAddExternalReference(ExternalEntityReference reference);

    bool TryAddException(ReconciliationExceptionEntry exception);

    IReadOnlyList<ExternalEntityReference> GetExternalReferences();

    IReadOnlyList<ReconciliationExceptionEntry> GetExceptions();
}

/// <summary>
/// Thread-safe, deterministic in-memory implementation of <see cref="IMdmIngestionStateStore"/>.
/// Performs zero database writes and deduplicates by natural composite keys.
/// </summary>
public sealed class InMemoryMdmIngestionStateStore : IMdmIngestionStateStore
{
    private readonly ConcurrentDictionary<string, ExternalEntityReference> _references = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, ReconciliationExceptionEntry> _exceptions = new(StringComparer.OrdinalIgnoreCase);

    public bool TryAddExternalReference(ExternalEntityReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        var key = BuildReferenceKey(reference);
        return _references.TryAdd(key, reference);
    }

    public bool TryAddException(ReconciliationExceptionEntry exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var key = BuildExceptionKey(exception);
        return _exceptions.TryAdd(key, exception);
    }

    public IReadOnlyList<ExternalEntityReference> GetExternalReferences() =>
        _references.Values
            .OrderBy(r => r.SourceFiscalYear, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.EntityType)
            .ThenBy(r => r.ExternalId, StringComparer.OrdinalIgnoreCase)
            .ToList();

    public IReadOnlyList<ReconciliationExceptionEntry> GetExceptions() =>
        _exceptions.Values
            .OrderBy(e => e.SourceFiscalYear, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.ExceptionCode, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.NormalizedKey, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static string BuildReferenceKey(ExternalEntityReference r) =>
        $"{r.SourceSystem}|{(int)r.EntityType}|{r.ExternalId}|{r.SourceFiscalYear}";

    private static string BuildExceptionKey(ReconciliationExceptionEntry e) =>
        $"{e.BatchId}|{e.SourceFiscalYear}|{e.ExceptionCode}|{e.NormalizedKey}";
}

public interface IRaintechIngestionPipeline
{
    RaintechIngestionSummary Execute(RaintechIngestionRequest request);
}

/// <summary>
/// Orchestrates read-only Raintech CSV staging ingestion:
/// 1. Manifest verification (<see cref="RaintechManifestVerifier"/>)
/// 2. Header normalization (<see cref="RaintechHeaderNormalizer"/>)
/// 3. Staging reconciliation (<see cref="RaintechStagingReconciler"/>)
/// 4. Idempotent <see cref="ExternalEntityReference"/> mapping
/// 5. Structured <see cref="ReconciliationExceptionEntry"/> reporting
/// Never modifies source files, never writes to live billing/stock tables, and uses zero AI/LLM logic.
/// </summary>
public sealed class RaintechIngestionPipeline : IRaintechIngestionPipeline
{
    public const string SourceSystem = "RAINTECH";

    public const string StageManifestVerification = "ManifestVerification";
    public const string StageHeaderNormalization = "HeaderNormalization";
    public const string StageStagingReconciliation = "StagingReconciliation";
    public const string StageExternalReferenceMapping = "ExternalReferenceMapping";
    public const string StageExceptionReporting = "ExceptionReporting";

    private static readonly string[] KnownDataFiles =
    [
        "Purchases.csv",
        "Purchase_Details.csv",
        "Sales.csv",
        "Sales_Details.csv",
        "Stock_Movements.csv"
    ];

    private readonly IMdmIngestionStateStore _stateStore;

    public RaintechIngestionPipeline(IMdmIngestionStateStore? stateStore = null)
    {
        _stateStore = stateStore ?? new InMemoryMdmIngestionStateStore();
    }

    public RaintechIngestionSummary Execute(RaintechIngestionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.StagingDirectoryPath))
            throw new ArgumentException("StagingDirectoryPath is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.FiscalYearLabel))
            throw new ArgumentException("FiscalYearLabel is required.", nameof(request));

        var dir = request.StagingDirectoryPath;
        var fiscalYear = request.FiscalYearLabel.Trim().ToUpperInvariant();
        var nowUtc = (request.TimestampUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var stages = new List<string>(5);
        var createdReferences = new List<ExternalEntityReference>();
        var emittedExceptions = new List<ReconciliationExceptionEntry>();
        var skippedDuplicates = 0;

        // Stage 1: Manifest Verification (fail-fast gate before normalization or reconciliation)
        stages.Add(StageManifestVerification);
        var manifestPath = Path.Combine(dir, RaintechStagingReconciler.ManifestFileName);
        if (!File.Exists(manifestPath))
        {
            var batchId = ResolveBatchId(request.BatchId, fiscalYear, null);
            var exc = new ReconciliationExceptionEntry(
                BatchId: batchId,
                SourceFiscalYear: fiscalYear,
                SourceFile: RaintechStagingReconciler.ManifestFileName,
                EntityType: ExternalEntityType.StockMovement,
                NormalizedKey: $"{SourceSystem}|{fiscalYear}|{RaintechStagingReconciler.ManifestFileName}",
                ExceptionCode: "EXC-MANIFEST-MISSING",
                Reason: $"Missing manifest file '{RaintechStagingReconciler.ManifestFileName}'.",
                Severity: ReconciliationExceptionSeverity.Critical,
                Status: ExternalReferenceStatus.Rejected,
                RecordedAtUtc: nowUtc);

            stages.Add(StageExceptionReporting);
            if (_stateStore.TryAddException(exc))
                emittedExceptions.Add(exc);
            else
                skippedDuplicates++;

            return new RaintechIngestionSummary(
                BatchId: batchId,
                FiscalYear: fiscalYear,
                ManifestVerified: false,
                ShortCircuited: true,
                FailureReason: exc.Reason,
                TotalProcessed: 0,
                MatchedCount: 0,
                MismatchedCount: emittedExceptions.Count,
                SkippedDuplicateCount: skippedDuplicates,
                ExecutionStages: stages,
                ReconciliationReport: null,
                CreatedReferences: createdReferences,
                Exceptions: emittedExceptions);
        }

        var manifestBytes = ReadAllBytesReadOnly(manifestPath);
        var manifestHash = Convert.ToHexString(SHA256.HashData(manifestBytes));
        var manifestCsv = Encoding.UTF8.GetString(manifestBytes);
        var resolvedBatchId = ResolveBatchId(request.BatchId, fiscalYear, manifestHash);

        IReadOnlyList<ManifestVerificationItem> verificationItems;
        try
        {
            verificationItems = RaintechManifestVerifier.VerifyDirectory(dir, manifestCsv);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            var exc = new ReconciliationExceptionEntry(
                BatchId: resolvedBatchId,
                SourceFiscalYear: fiscalYear,
                SourceFile: RaintechStagingReconciler.ManifestFileName,
                EntityType: ExternalEntityType.StockMovement,
                NormalizedKey: $"{SourceSystem}|{fiscalYear}|{RaintechStagingReconciler.ManifestFileName}",
                ExceptionCode: "EXC-MANIFEST-INVALID",
                Reason: $"Invalid manifest: {ex.Message}",
                Severity: ReconciliationExceptionSeverity.Critical,
                Status: ExternalReferenceStatus.Rejected,
                RecordedAtUtc: nowUtc);

            stages.Add(StageExceptionReporting);
            if (_stateStore.TryAddException(exc))
                emittedExceptions.Add(exc);
            else
                skippedDuplicates++;

            return new RaintechIngestionSummary(
                BatchId: resolvedBatchId,
                FiscalYear: fiscalYear,
                ManifestVerified: false,
                ShortCircuited: true,
                FailureReason: exc.Reason,
                TotalProcessed: 0,
                MatchedCount: 0,
                MismatchedCount: emittedExceptions.Count,
                SkippedDuplicateCount: skippedDuplicates,
                ExecutionStages: stages,
                ReconciliationReport: null,
                CreatedReferences: createdReferences,
                Exceptions: emittedExceptions);
        }

        var failedItems = verificationItems
            .Where(i => i.Status != ManifestVerificationStatus.Pass)
            .ToList();

        if (failedItems.Count > 0)
        {
            stages.Add(StageExceptionReporting);
            var reasonSummary = string.Join("; ", failedItems.Select(f => $"{f.FileName}: {f.Status}"));
            foreach (var failed in failedItems)
            {
                var exc = new ReconciliationExceptionEntry(
                    BatchId: resolvedBatchId,
                    SourceFiscalYear: fiscalYear,
                    SourceFile: failed.FileName,
                    EntityType: InferEntityType(failed.FileName),
                    NormalizedKey: $"{SourceSystem}|{fiscalYear}|{failed.FileName.ToUpperInvariant()}",
                    ExceptionCode: failed.Status == ManifestVerificationStatus.Missing
                        ? "EXC-MANIFEST-FILE-MISSING"
                        : "EXC-MANIFEST-HASH-MISMATCH",
                    Reason: $"Manifest verification failed for '{failed.FileName}': {failed.Status}.",
                    Severity: ReconciliationExceptionSeverity.Critical,
                    Status: ExternalReferenceStatus.Rejected,
                    RecordedAtUtc: nowUtc);

                if (_stateStore.TryAddException(exc))
                    emittedExceptions.Add(exc);
                else
                    skippedDuplicates++;
            }

            return new RaintechIngestionSummary(
                BatchId: resolvedBatchId,
                FiscalYear: fiscalYear,
                ManifestVerified: false,
                ShortCircuited: true,
                FailureReason: $"Manifest verification failed ({reasonSummary}).",
                TotalProcessed: 0,
                MatchedCount: 0,
                MismatchedCount: emittedExceptions.Count,
                SkippedDuplicateCount: skippedDuplicates,
                ExecutionStages: stages,
                ReconciliationReport: null,
                CreatedReferences: createdReferences,
                Exceptions: emittedExceptions);
        }

        var verifiedFileHashes = verificationItems
            .Where(i => i.ActualSha256 is not null)
            .ToDictionary(i => Path.GetFileName(i.FileName), i => i.ActualSha256!, StringComparer.OrdinalIgnoreCase);

        // Stage 2: Header Normalization (read-only header scan)
        stages.Add(StageHeaderNormalization);
        var discoveredEntities = new Dictionary<(ExternalEntityType Type, string ExternalId), string>();
        foreach (var fileName in KnownDataFiles)
        {
            var fullPath = Path.Combine(dir, fileName);
            if (!File.Exists(fullPath))
                continue;

            var rows = ReadCsvRowsReadOnly(fullPath, out var rawHeaders);
            var headerMap = RaintechHeaderNormalizer.NormalizeHeaders(fileName, rawHeaders);
            var fileHash = verifiedFileHashes.TryGetValue(fileName, out var h) ? h : manifestHash;

            ExtractExternalEntities(fileName, rows, headerMap, fileHash, discoveredEntities);
        }

        // Stage 3: Staging Reconciliation (reuses RaintechStagingReconciler directly)
        stages.Add(StageStagingReconciliation);
        var report = RaintechStagingReconciler.ReconcileFiscalYearDirectory(dir, fiscalYear);
        if (!report.ManifestVerified)
        {
            stages.Add(StageExceptionReporting);
            var exc = new ReconciliationExceptionEntry(
                BatchId: resolvedBatchId,
                SourceFiscalYear: fiscalYear,
                SourceFile: RaintechStagingReconciler.ManifestFileName,
                EntityType: ExternalEntityType.StockMovement,
                NormalizedKey: $"{SourceSystem}|{fiscalYear}|{RaintechStagingReconciler.ManifestFileName}",
                ExceptionCode: "EXC-RECONCILE-MANIFEST-FAIL",
                Reason: report.FailureReason ?? "Manifest verification failed during reconciliation.",
                Severity: ReconciliationExceptionSeverity.Critical,
                Status: ExternalReferenceStatus.Rejected,
                RecordedAtUtc: nowUtc);

            if (_stateStore.TryAddException(exc))
                emittedExceptions.Add(exc);
            else
                skippedDuplicates++;

            return new RaintechIngestionSummary(
                BatchId: resolvedBatchId,
                FiscalYear: fiscalYear,
                ManifestVerified: false,
                ShortCircuited: true,
                FailureReason: exc.Reason,
                TotalProcessed: 0,
                MatchedCount: 0,
                MismatchedCount: emittedExceptions.Count,
                SkippedDuplicateCount: skippedDuplicates,
                ExecutionStages: stages,
                ReconciliationReport: report,
                CreatedReferences: createdReferences,
                Exceptions: emittedExceptions);
        }

        var ambiguousProductIds = new HashSet<string>(
            report.Exceptions
                .Where(e => !string.IsNullOrWhiteSpace(e.ProductId))
                .Select(e => e.ProductId.Trim()),
            StringComparer.OrdinalIgnoreCase);

        // Stage 4: Idempotent ExternalEntityReference Mapping
        stages.Add(StageExternalReferenceMapping);
        foreach (var ((entityType, externalId), sourceSha256) in discoveredEntities
                     .OrderBy(kv => kv.Key.Type)
                     .ThenBy(kv => kv.Key.ExternalId, StringComparer.OrdinalIgnoreCase))
        {
            var isAmbiguousProduct = entityType == ExternalEntityType.Product && ambiguousProductIds.Contains(externalId);
            var status = isAmbiguousProduct
                ? ExternalReferenceStatus.Ambiguous
                : ExternalReferenceStatus.Verified;

            var reference = ExternalEntityReference.Create(
                sourceSystem: SourceSystem,
                entityType: entityType,
                externalId: externalId,
                canonicalEntityId: CreateDeterministicGuid($"{SourceSystem}|{(int)entityType}|{externalId.ToUpperInvariant()}"),
                sourceFiscalYear: fiscalYear,
                sourceSha256: sourceSha256,
                status: status,
                createdAtUtc: nowUtc,
                id: CreateDeterministicGuid($"REF|{SourceSystem}|{(int)entityType}|{externalId.ToUpperInvariant()}|{fiscalYear}"));

            if (_stateStore.TryAddExternalReference(reference))
                createdReferences.Add(reference);
            else
                skippedDuplicates++;
        }

        // Stage 5: Structured Reconciliation Exception Reporting
        stages.Add(StageExceptionReporting);
        foreach (var row in report.Exceptions)
        {
            var excCode = Path.GetFileNameWithoutExtension(row.SourceFile).ToUpperInvariant();
            if (!excCode.StartsWith("EXC-", StringComparison.OrdinalIgnoreCase))
                excCode = $"EXC-{excCode}";

            var normalizedKey = $"{SourceSystem}|{fiscalYear}|{row.SourceFile.ToUpperInvariant()}|{row.MovementId.Trim().ToUpperInvariant()}|{row.ProductId.Trim().ToUpperInvariant()}|{row.TransactionReference.Trim().ToUpperInvariant()}";

            var entry = new ReconciliationExceptionEntry(
                BatchId: resolvedBatchId,
                SourceFiscalYear: fiscalYear,
                SourceFile: row.SourceFile,
                EntityType: ExternalEntityType.StockMovement,
                NormalizedKey: normalizedKey,
                ExceptionCode: excCode,
                Reason: string.IsNullOrWhiteSpace(row.Issue)
                    ? "Preserved reconciliation exception routed to review."
                    : row.Issue,
                Severity: ReconciliationExceptionSeverity.Warning,
                Status: row.Status,
                RecordedAtUtc: nowUtc);

            if (_stateStore.TryAddException(entry))
                emittedExceptions.Add(entry);
            else
                skippedDuplicates++;
        }

        if (report.PurchaseDetailsMissingProductName > 0)
        {
            var entry = new ReconciliationExceptionEntry(
                BatchId: resolvedBatchId,
                SourceFiscalYear: fiscalYear,
                SourceFile: "Purchase_Details.csv",
                EntityType: ExternalEntityType.PurchaseLine,
                NormalizedKey: $"{SourceSystem}|{fiscalYear}|PURCHASE_DETAILS.CSV|MISSING_PRODUCT_NAME",
                ExceptionCode: "EXC-MISSING-PRODUCT-NAME",
                Reason: $"{report.PurchaseDetailsMissingProductName} purchase detail row(s) are missing ProductName.",
                Severity: ReconciliationExceptionSeverity.Warning,
                Status: ExternalReferenceStatus.PendingReview,
                RecordedAtUtc: nowUtc);

            if (_stateStore.TryAddException(entry))
                emittedExceptions.Add(entry);
            else
                skippedDuplicates++;
        }

        if (report.MovementVsDocumentVariance != 0m)
        {
            var entry = new ReconciliationExceptionEntry(
                BatchId: resolvedBatchId,
                SourceFiscalYear: fiscalYear,
                SourceFile: "Stock_Movements.csv",
                EntityType: ExternalEntityType.StockMovement,
                NormalizedKey: $"{SourceSystem}|{fiscalYear}|STOCK_MOVEMENTS.CSV|DOC_VARIANCE",
                ExceptionCode: "EXC-STOCK-VARIANCE",
                Reason: $"Stock movement net variance ({report.StockNetVariance}) differs from document net quantity ({report.ExpectedNetFromDocuments}) by {report.MovementVsDocumentVariance}.",
                Severity: ReconciliationExceptionSeverity.Error,
                Status: ExternalReferenceStatus.PendingReview,
                RecordedAtUtc: nowUtc);

            if (_stateStore.TryAddException(entry))
                emittedExceptions.Add(entry);
            else
                skippedDuplicates++;
        }

        var totalProcessed = report.RowCounts.Values.Sum();
        var matchedCount = createdReferences.Count(r => r.Status == ExternalReferenceStatus.Verified);

        return new RaintechIngestionSummary(
            BatchId: resolvedBatchId,
            FiscalYear: fiscalYear,
            ManifestVerified: true,
            ShortCircuited: false,
            FailureReason: null,
            TotalProcessed: totalProcessed,
            MatchedCount: matchedCount,
            MismatchedCount: emittedExceptions.Count,
            SkippedDuplicateCount: skippedDuplicates,
            ExecutionStages: stages,
            ReconciliationReport: report,
            CreatedReferences: createdReferences,
            Exceptions: emittedExceptions);
    }

    private static string ResolveBatchId(string? suppliedBatchId, string fiscalYear, string? manifestHash)
    {
        if (!string.IsNullOrWhiteSpace(suppliedBatchId))
            return suppliedBatchId.Trim();

        var suffix = string.IsNullOrWhiteSpace(manifestHash)
            ? "NO-MANIFEST"
            : manifestHash[..12];

        return $"{SourceSystem}-{fiscalYear}-{suffix}";
    }

    private static void ExtractExternalEntities(
        string fileName,
        IReadOnlyList<Dictionary<string, string>> rows,
        IReadOnlyDictionary<string, string> headerMap,
        string fileHash,
        IDictionary<(ExternalEntityType Type, string ExternalId), string> target)
    {
        var key = fileName.ToLowerInvariant();
        foreach (var row in rows)
        {
            switch (key)
            {
                case "purchases.csv":
                    TryRecord(target, ExternalEntityType.Supplier, GetMappedValue(row, headerMap, "SupplierID", "SupplierId"), fileHash);
                    TryRecord(target, ExternalEntityType.PurchaseHeader, GetMappedValue(row, headerMap, "InvoiceNumber", "InvoiceNo", "InvNo"), fileHash);
                    break;
                case "purchase_details.csv":
                    TryRecord(target, ExternalEntityType.Product, GetMappedValue(row, headerMap, "ProductID", "ProductId"), fileHash);
                    break;
                case "sales.csv":
                    TryRecord(target, ExternalEntityType.Customer, GetMappedValue(row, headerMap, "Customer_ID", "CustomerID", "CustomerId"), fileHash);
                    TryRecord(target, ExternalEntityType.SaleHeader, GetMappedValue(row, headerMap, "InvoiceNumber", "InvoiceNo", "InvNo"), fileHash);
                    break;
                case "sales_details.csv":
                    TryRecord(target, ExternalEntityType.Product, GetMappedValue(row, headerMap, "ProductID", "ProductId"), fileHash);
                    break;
                case "stock_movements.csv":
                    TryRecord(target, ExternalEntityType.Product, GetMappedValue(row, headerMap, "ProductID", "ProductId"), fileHash);
                    break;
            }
        }
    }

    private static void TryRecord(
        IDictionary<(ExternalEntityType Type, string ExternalId), string> target,
        ExternalEntityType type,
        string? value,
        string fileHash)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;

        var normalized = value.Trim();
        target.TryAdd((type, normalized), fileHash);
    }

    private static ExternalEntityType InferEntityType(string fileName) =>
        Path.GetFileName(fileName).ToLowerInvariant() switch
        {
            "purchases.csv" => ExternalEntityType.PurchaseHeader,
            "purchase_details.csv" => ExternalEntityType.PurchaseLine,
            "sales.csv" => ExternalEntityType.SaleHeader,
            "sales_details.csv" => ExternalEntityType.SaleLine,
            _ => ExternalEntityType.StockMovement
        };

    private static byte[] ReadAllBytesReadOnly(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private static List<Dictionary<string, string>> ReadCsvRowsReadOnly(string filePath, out string[] headers)
    {
        var text = Encoding.UTF8.GetString(ReadAllBytesReadOnly(filePath));
        var lines = text.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries);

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

    private static string[] SplitCsvLine(string line) =>
        line.Split(',').Select(c => c.Trim().Trim('"')).ToArray();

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

    private static Guid CreateDeterministicGuid(string key)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return new Guid(hash.AsSpan(0, 16));
    }
}
