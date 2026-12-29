using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Chandanala.ERP.Domain.Mdm;

namespace Chandanala.ERP.Application.Mdm;

public enum LegacyErpSourceType
{
    Raintech = 1,
    MargErp = 2,
    ProfitMaker = 3,
    GenericCsv = 4
}

public sealed record ErpMergeProfile(
    LegacyErpSourceType SourceType,
    string DisplayName,
    string Description,
    IReadOnlyDictionary<string, string> HeaderAliases)
{
    public IReadOnlyDictionary<string, string> NormalizeHeaders(string fileName, IReadOnlyList<string> rawHeaders)
    {
        ArgumentNullException.ThrowIfNull(rawHeaders);

        if (SourceType == LegacyErpSourceType.Raintech)
        {
            var raintechMap = RaintechHeaderNormalizer.NormalizeHeaders(
                string.IsNullOrWhiteSpace(fileName) ? "generic.csv" : fileName,
                rawHeaders);

            var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in rawHeaders)
            {
                var trimmed = raw.Trim();
                if (raintechMap.TryGetValue(trimmed, out var canonical) && !string.Equals(canonical, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    merged[trimmed] = canonical;
                }
                else if (HeaderAliases.TryGetValue(trimmed, out var aliasCanonical))
                {
                    merged[trimmed] = aliasCanonical;
                }
                else
                {
                    merged[trimmed] = trimmed;
                }
            }

            return merged;
        }

        var normalized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in rawHeaders)
        {
            var trimmed = raw.Trim();
            normalized[trimmed] = HeaderAliases.TryGetValue(trimmed, out var canonical)
                ? canonical
                : trimmed;
        }

        return normalized;
    }
}

public static class ErpMergeProfileRegistry
{
    private static readonly IReadOnlyList<ErpMergeProfile> Profiles =
    [
        new(
            LegacyErpSourceType.Raintech,
            "Raintech",
            "Reuses RaintechHeaderNormalizer and manifest/reconciliation conventions across FY exports.",
            BuildAliases(new (string Alias, string Canonical)[]
            {
                ("ProductName", "ProductName"),
                ("ProdName", "ProductName"),
                ("ProductID", "ProductCode"),
                ("BatchNo", "BatchNumber"),
                ("Expiry", "ExpiryDate"),
                ("ExpDate", "ExpiryDate"),
                ("HSN", "HsnCode"),
                ("HSNCode", "HsnCode"),
                ("MRP", "Mrp"),
                ("PTR", "Ptr"),
                ("Qty", "Quantity"),
                ("FreeQty", "FreeQty"),
                ("SupplierID", "SupplierCode"),
                ("Customer_ID", "CustomerCode"),
                ("GSTIN", "Gstin"),
                ("InvoiceNo", "InvoiceNumber"),
                ("InvNo", "InvoiceNumber")
            })),
        new(
            LegacyErpSourceType.MargErp,
            "Marg ERP",
            "Maps standard Marg ERP pharmacy export column aliases into canonical keys.",
            BuildAliases(new (string Alias, string Canonical)[]
            {
                ("ITEM_NAME", "ProductName"),
                ("PRODNAME", "ProductName"),
                ("ITEM", "ProductName"),
                ("ITEM_CODE", "ProductCode"),
                ("BATCH_NO", "BatchNumber"),
                ("BATCH", "BatchNumber"),
                ("EXP_DT", "ExpiryDate"),
                ("EXPIRY", "ExpiryDate"),
                ("HSN_CODE", "HsnCode"),
                ("HSN", "HsnCode"),
                ("MRP", "Mrp"),
                ("P_RATE", "Ptr"),
                ("PTR", "Ptr"),
                ("QTY", "Quantity"),
                ("CLOSE_QTY", "Quantity"),
                ("FREE_QTY", "FreeQty"),
                ("FREE", "FreeQty"),
                ("PARTY_CODE", "SupplierCode"),
                ("SUP_CODE", "SupplierCode"),
                ("CUST_CODE", "CustomerCode"),
                ("GSTIN", "Gstin"),
                ("GST_NO", "Gstin"),
                ("BILL_NO", "InvoiceNumber"),
                ("INV_NO", "InvoiceNumber"),
                ("BILL_DT", "InvoiceDate"),
                ("INV_DT", "InvoiceDate"),
                ("CGST_AMT", "CGSTAmt"),
                ("SGST_AMT", "SGSTAmt"),
                ("IGST_AMT", "IGSTAmt"),
                ("NET_AMT", "GrandTotal"),
                ("BILL_AMT", "GrandTotal")
            })),
        new(
            LegacyErpSourceType.ProfitMaker,
            "Profit Maker",
            "Maps standard Profit Maker pharmacy export column aliases into canonical keys.",
            BuildAliases(new (string Alias, string Canonical)[]
            {
                ("ItemName", "ProductName"),
                ("Description", "ProductName"),
                ("ItemCode", "ProductCode"),
                ("BatchNo", "BatchNumber"),
                ("LotNo", "BatchNumber"),
                ("ExpDate", "ExpiryDate"),
                ("Expiry", "ExpiryDate"),
                ("HSN", "HsnCode"),
                ("HSNCode", "HsnCode"),
                ("MRP", "Mrp"),
                ("MaxRetailPrice", "Mrp"),
                ("TradeRate", "Ptr"),
                ("PTR", "Ptr"),
                ("Qty", "Quantity"),
                ("StockQty", "Quantity"),
                ("Free", "FreeQty"),
                ("BonusQty", "FreeQty"),
                ("SuppCode", "SupplierCode"),
                ("VendorCode", "SupplierCode"),
                ("CustCode", "CustomerCode"),
                ("ClientCode", "CustomerCode"),
                ("GSTNo", "Gstin"),
                ("GSTIN", "Gstin"),
                ("VoucherNo", "InvoiceNumber"),
                ("InvNo", "InvoiceNumber"),
                ("VoucherDate", "InvoiceDate"),
                ("InvDate", "InvoiceDate"),
                ("CGST", "CGSTAmt"),
                ("SGST", "SGSTAmt"),
                ("IGST", "IGSTAmt"),
                ("TotalAmt", "GrandTotal"),
                ("NetTotal", "GrandTotal")
            })),
        new(
            LegacyErpSourceType.GenericCsv,
            "Generic CSV / Excel Export",
            "Canonical CSV preset for clean exports using standard column names.",
            BuildAliases(new (string Alias, string Canonical)[]
            {
                ("ProductName", "ProductName"),
                ("ProductCode", "ProductCode"),
                ("BatchNumber", "BatchNumber"),
                ("ExpiryDate", "ExpiryDate"),
                ("HsnCode", "HsnCode"),
                ("Mrp", "Mrp"),
                ("Ptr", "Ptr"),
                ("Quantity", "Quantity"),
                ("FreeQty", "FreeQty"),
                ("SupplierCode", "SupplierCode"),
                ("CustomerCode", "CustomerCode"),
                ("Gstin", "Gstin"),
                ("InvoiceNumber", "InvoiceNumber"),
                ("InvoiceDate", "InvoiceDate"),
                ("CGSTAmt", "CGSTAmt"),
                ("SGSTAmt", "SGSTAmt"),
                ("IGSTAmt", "IGSTAmt"),
                ("GrandTotal", "GrandTotal")
            }))
    ];

    public static IReadOnlyList<ErpMergeProfile> GetAll() => Profiles;

    public static ErpMergeProfile Get(LegacyErpSourceType sourceType) =>
        Profiles.FirstOrDefault(p => p.SourceType == sourceType)
        ?? throw new ArgumentOutOfRangeException(nameof(sourceType), sourceType, "Unsupported legacy ERP source type.");

    private static IReadOnlyDictionary<string, string> BuildAliases(IEnumerable<(string Alias, string Canonical)> items)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (alias, canonical) in items)
        {
            dict[alias] = canonical;
        }
        return dict;
    }
}

public sealed record ErpMergeDryRunRequest(
    LegacyErpSourceType SourceType,
    string FileName,
    byte[] ContentBytes,
    string FiscalYearLabel = "STAGING",
    DateTimeOffset? TimestampUtc = null);

public sealed record ErpMergeDryRunResult(
    string BatchId,
    LegacyErpSourceType SourceType,
    string FileName,
    string ContentSha256,
    bool IsDryRun,
    int TotalProcessed,
    int MatchedCount,
    int MismatchedCount,
    int SkippedDuplicateCount,
    IReadOnlyDictionary<string, string> NormalizedHeaders,
    IReadOnlyList<ReconciliationExceptionEntry> Exceptions);

public interface IErpMergeDryRunService
{
    bool IsAuthorized(ClaimsPrincipal? user);

    ErpMergeDryRunResult RunDryRun(ErpMergeDryRunRequest request, ClaimsPrincipal? user);
}

/// <summary>
/// Strict read-only, dry-run ERP merge preview orchestrator backed by <see cref="IMdmIngestionStateStore"/>.
/// Enforces Admin/Administrator/Owner authorization, validates CSV bounds, never writes raw PII to logs,
/// never mutates live inventory, billing, or GL tables, and uses zero AI/LLM logic.
/// </summary>
public sealed class ErpMergeDryRunService : IErpMergeDryRunService
{
    public const int MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB strict safety cap

    private static readonly string[] AllowedRoles = ["Admin", "Administrator", "Owner"];

    private readonly IMdmIngestionStateStore _stateStore;

    public ErpMergeDryRunService(IMdmIngestionStateStore? stateStore = null)
    {
        _stateStore = stateStore ?? new InMemoryMdmIngestionStateStore();
    }

    public bool IsAuthorized(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
            return false;

        return AllowedRoles.Any(user.IsInRole);
    }

    public ErpMergeDryRunResult RunDryRun(ErpMergeDryRunRequest request, ClaimsPrincipal? user)
    {
        if (!IsAuthorized(user))
            throw new UnauthorizedAccessException("Only Admin, Administrator, or Owner roles may execute ERP merge dry-run checks.");

        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.FileName))
            throw new ArgumentException("FileName is required.", nameof(request));

        var safeFileName = Path.GetFileName(request.FileName.Trim());
        if (!safeFileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only .csv files are supported for staging dry-run checks.");

        if (request.ContentBytes is null || request.ContentBytes.Length == 0)
            throw new ArgumentException("Uploaded CSV content cannot be empty.", nameof(request));

        if (request.ContentBytes.Length > MaxFileSizeBytes)
            throw new InvalidOperationException($"File exceeds maximum allowed size of {MaxFileSizeBytes / (1024 * 1024)} MB.");

        var profile = ErpMergeProfileRegistry.Get(request.SourceType);
        var sourceSystem = request.SourceType.ToString().ToUpperInvariant();
        var fiscalYear = string.IsNullOrWhiteSpace(request.FiscalYearLabel)
            ? "STAGING"
            : request.FiscalYearLabel.Trim().ToUpperInvariant();
        var nowUtc = (request.TimestampUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();

        var contentSha256 = Convert.ToHexString(SHA256.HashData(request.ContentBytes));
        var batchId = $"{sourceSystem}-{fiscalYear}-{contentSha256[..12]}";

        var text = Encoding.UTF8.GetString(request.ContentBytes);
        var lines = text.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0)
            throw new FormatException("CSV file contains no readable header row.");

        var rawHeaders = SplitCsvLine(lines[0]);
        var normalizedHeaders = profile.NormalizeHeaders(safeFileName, rawHeaders);

        var matchedCount = 0;
        var skippedDuplicates = 0;
        var emittedExceptions = new List<ReconciliationExceptionEntry>();
        var totalRows = 0;

        for (var i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
                continue;

            totalRows++;
            var cols = SplitCsvLine(lines[i]);
            var rowByCanonical = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            for (var c = 0; c < rawHeaders.Length; c++)
            {
                var rawHeader = rawHeaders[c].Trim();
                var canonical = normalizedHeaders.TryGetValue(rawHeader, out var mapped) ? mapped : rawHeader;
                var value = c < cols.Length ? cols[c] : string.Empty;
                if (!rowByCanonical.ContainsKey(canonical))
                    rowByCanonical[canonical] = value;
            }

            var productName = GetValue(rowByCanonical, "ProductName");
            var productCode = GetValue(rowByCanonical, "ProductCode");
            var supplierCode = GetValue(rowByCanonical, "SupplierCode");
            var batchNo = GetValue(rowByCanonical, "BatchNumber");
            var qtyText = GetValue(rowByCanonical, "Quantity");

            // Validate required product identifier/name
            if (string.IsNullOrWhiteSpace(productName) && string.IsNullOrWhiteSpace(productCode))
            {
                var exc = new ReconciliationExceptionEntry(
                    BatchId: batchId,
                    SourceFiscalYear: fiscalYear,
                    SourceFile: safeFileName,
                    EntityType: ExternalEntityType.Product,
                    NormalizedKey: $"{sourceSystem}|{fiscalYear}|{safeFileName.ToUpperInvariant()}|ROW-{i + 1}|MISSING_PRODUCT",
                    ExceptionCode: "EXC-MISSING-PRODUCT-NAME",
                    Reason: $"Row {i + 1} is missing both ProductName and ProductCode.",
                    Severity: ReconciliationExceptionSeverity.Warning,
                    Status: ExternalReferenceStatus.PendingReview,
                    RecordedAtUtc: nowUtc);

                if (_stateStore.TryAddException(exc))
                    emittedExceptions.Add(exc);
                else
                    skippedDuplicates++;

                continue;
            }

            // Validate optional quantity when provided
            if (!string.IsNullOrWhiteSpace(qtyText) && !decimal.TryParse(qtyText, out _))
            {
                var keyToken = !string.IsNullOrWhiteSpace(productCode) ? productCode : productName;
                var exc = new ReconciliationExceptionEntry(
                    BatchId: batchId,
                    SourceFiscalYear: fiscalYear,
                    SourceFile: safeFileName,
                    EntityType: ExternalEntityType.StockMovement,
                    NormalizedKey: $"{sourceSystem}|{fiscalYear}|{safeFileName.ToUpperInvariant()}|ROW-{i + 1}|{keyToken!.ToUpperInvariant()}|INVALID_QTY",
                    ExceptionCode: "EXC-INVALID-QTY",
                    Reason: $"Row {i + 1} has a non-numeric quantity value.",
                    Severity: ReconciliationExceptionSeverity.Error,
                    Status: ExternalReferenceStatus.PendingReview,
                    RecordedAtUtc: nowUtc);

                if (_stateStore.TryAddException(exc))
                    emittedExceptions.Add(exc);
                else
                    skippedDuplicates++;

                continue;
            }

            // Record deterministic idempotent ExternalEntityReference (staging only — zero live mutations)
            var externalKey = !string.IsNullOrWhiteSpace(productCode)
                ? productCode!
                : $"{productName!.Trim()}|{(batchNo ?? string.Empty).Trim()}";

            var reference = ExternalEntityReference.Create(
                sourceSystem: sourceSystem,
                entityType: ExternalEntityType.Product,
                externalId: externalKey,
                canonicalEntityId: CreateDeterministicGuid($"{sourceSystem}|PRODUCT|{externalKey.ToUpperInvariant()}"),
                sourceFiscalYear: fiscalYear,
                sourceSha256: contentSha256,
                status: ExternalReferenceStatus.PendingReview,
                createdAtUtc: nowUtc,
                id: CreateDeterministicGuid($"REF|{sourceSystem}|PRODUCT|{externalKey.ToUpperInvariant()}|{fiscalYear}"));

            if (_stateStore.TryAddExternalReference(reference))
                matchedCount++;
            else
                skippedDuplicates++;

            if (!string.IsNullOrWhiteSpace(supplierCode))
            {
                var supRef = ExternalEntityReference.Create(
                    sourceSystem: sourceSystem,
                    entityType: ExternalEntityType.Supplier,
                    externalId: supplierCode!,
                    canonicalEntityId: CreateDeterministicGuid($"{sourceSystem}|SUPPLIER|{supplierCode!.ToUpperInvariant()}"),
                    sourceFiscalYear: fiscalYear,
                    sourceSha256: contentSha256,
                    status: ExternalReferenceStatus.PendingReview,
                    createdAtUtc: nowUtc,
                    id: CreateDeterministicGuid($"REF|{sourceSystem}|SUPPLIER|{supplierCode.ToUpperInvariant()}|{fiscalYear}"));

                if (!_stateStore.TryAddExternalReference(supRef))
                    skippedDuplicates++;
            }
        }

        return new ErpMergeDryRunResult(
            BatchId: batchId,
            SourceType: request.SourceType,
            FileName: safeFileName,
            ContentSha256: contentSha256,
            IsDryRun: true,
            TotalProcessed: totalRows,
            MatchedCount: matchedCount,
            MismatchedCount: emittedExceptions.Count,
            SkippedDuplicateCount: skippedDuplicates,
            NormalizedHeaders: normalizedHeaders,
            Exceptions: emittedExceptions);
    }

    private static string? GetValue(IReadOnlyDictionary<string, string> row, string key) =>
        row.TryGetValue(key, out var val) ? val.Trim() : null;

    private static string[] SplitCsvLine(string line) =>
        line.Split(',').Select(c => c.Trim().Trim('"')).ToArray();

    private static Guid CreateDeterministicGuid(string key)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return new Guid(hash.AsSpan(0, 16));
    }
}
