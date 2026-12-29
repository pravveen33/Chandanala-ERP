using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Chandanala.ERP.Application.Core.ModuleToggles;
using Chandanala.ERP.Application.DocIntel.Models;
using Chandanala.ERP.Application.Mdm;
using Chandanala.ERP.Domain.Core;
using Chandanala.ERP.Domain.DocIntel.Entities;
using Chandanala.ERP.Domain.DocIntel.Enums;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.DocIntel.Services;

public sealed record DistributorManifestImportRequest(
    byte[] CsvBytes,
    string OriginalFileName,
    string SupplierCode,
    string InvoiceNumber,
    DateOnly InvoiceDate,
    string UploadedBy,
    string? TenantId = null,
    string? Remarks = null);

public sealed record DistributorManifestImportResult(
    bool IsDuplicate,
    Guid DocumentId,
    Guid? ProposalId,
    string DocumentCode,
    string BusinessDuplicateKey,
    string ContentSha256,
    int ValidLineCount,
    int WarningCount,
    IReadOnlyList<DistributorManifestRowWarning> Warnings,
    string? Message);

public interface IDistributorManifestImporter
{
    Task<DistributorManifestImportResult> ImportCsvAsync(
        DistributorManifestImportRequest request,
        CancellationToken ct = default);
}

/// <summary>
/// Deterministic, zero-token CSV distributor manifest importer.
/// Creates a <see cref="DocIntelDocument"/>, synthetic <see cref="OcrRun"/> (<c>DeterministicManifestImporter</c>),
/// and <see cref="DocumentProposal"/> (<see cref="ProposalStatus.DraftProposal"/>) for human review.
/// Never auto-posts to Batch, Stock, Purchase, or Finance GL tables.
/// </summary>
public sealed class DistributorManifestImporter : IDistributorManifestImporter
{
    public const string ProviderName = "DeterministicManifestImporter";
    public const string ProviderModel = "zero-token-csv-v1";
    public const int MaxCsvBytes = 10 * 1024 * 1024;

    private static readonly Dictionary<string, string> HeaderAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["productname"] = "ProductName",
        ["product_name"] = "ProductName",
        ["itemname"] = "ProductName",
        ["item_name"] = "ProductName",
        ["prodname"] = "ProductName",
        ["description"] = "ProductName",
        ["batchnumber"] = "BatchNumber",
        ["batchno"] = "BatchNumber",
        ["batch_no"] = "BatchNumber",
        ["batch"] = "BatchNumber",
        ["lotno"] = "BatchNumber",
        ["expirydate"] = "ExpiryDate",
        ["expiry"] = "ExpiryDate",
        ["expdate"] = "ExpiryDate",
        ["exp_dt"] = "ExpiryDate",
        ["exp"] = "ExpiryDate",
        ["quantity"] = "Quantity",
        ["qty"] = "Quantity",
        ["billedqty"] = "Quantity",
        ["freequantity"] = "FreeQuantity",
        ["freeqty"] = "FreeQuantity",
        ["free_qty"] = "FreeQuantity",
        ["free"] = "FreeQuantity",
        ["packsize"] = "PackSize",
        ["pack"] = "PackSize",
        ["packing"] = "PackSize",
        ["mrp"] = "Mrp",
        ["maxretailprice"] = "Mrp",
        ["ptrrate"] = "PtrRate",
        ["ptr"] = "PtrRate",
        ["rate"] = "PtrRate",
        ["p_rate"] = "PtrRate",
        ["traderate"] = "PtrRate",
        ["gstpercent"] = "GstPercent",
        ["gstper"] = "GstPercent",
        ["gst%"] = "GstPercent",
        ["gst"] = "GstPercent",
        ["taxper"] = "GstPercent",
        ["hsncode"] = "HsnCode",
        ["hsn_code"] = "HsnCode",
        ["hsn"] = "HsnCode"
    };

    private readonly IDocIntelDbContext _docIntelDb;
    private readonly IModuleToggleService _moduleToggleService;
    private readonly TimeProvider _timeProvider;

    public DistributorManifestImporter(
        IDocIntelDbContext docIntelDb,
        IModuleToggleService moduleToggleService,
        TimeProvider timeProvider)
    {
        _docIntelDb = docIntelDb ?? throw new ArgumentNullException(nameof(docIntelDb));
        _moduleToggleService = moduleToggleService ?? throw new ArgumentNullException(nameof(moduleToggleService));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public static string BuildBusinessDuplicateKey(
        string supplierCode,
        string invoiceNumber,
        DateOnly invoiceDate,
        string contentSha256,
        string? tenantId = null)
    {
        var hashPrefix = contentSha256.Trim().ToUpperInvariant();
        if (hashPrefix.Length > 16)
            hashPrefix = hashPrefix[..16];

        var coreKey = $"DIST|{supplierCode.Trim().ToUpperInvariant()}|{invoiceNumber.Trim().ToUpperInvariant()}|{invoiceDate:yyyy-MM-dd}|{hashPrefix}";
        return string.IsNullOrWhiteSpace(tenantId)
            ? coreKey
            : $"T:{tenantId.Trim().ToUpperInvariant()}|{coreKey}";
    }

    public static bool TryParseExpiryDate(string? raw, out DateOnly? expiryDate)
    {
        expiryDate = null;
        if (string.IsNullOrWhiteSpace(raw))
            return true;

        var trimmed = raw.Trim();
        string[] exactFormats = ["yyyy-MM-dd", "dd-MM-yyyy", "dd/MM/yyyy", "MM/dd/yyyy"];
        if (DateOnly.TryParseExact(trimmed, exactFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fullDate))
        {
            expiryDate = fullDate;
            return true;
        }

        string[] monthYearFormats = ["MM/yy", "MM-yy", "M/yy", "MM/yyyy", "MM-yyyy"];
        if (DateOnly.TryParseExact(trimmed, monthYearFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var myDate))
        {
            expiryDate = new DateOnly(myDate.Year, myDate.Month, DateTime.DaysInMonth(myDate.Year, myDate.Month));
            return true;
        }

        return false;
    }

    public async Task<DistributorManifestImportResult> ImportCsvAsync(
        DistributorManifestImportRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await _moduleToggleService.EnsureEnabledAsync(ModuleToggleCatalog.D9OptionalAI, ct);
        await _moduleToggleService.EnsureEnabledAsync(ModuleToggleCatalog.DocIntel, ct);

        if (request.CsvBytes is null || request.CsvBytes.Length == 0)
            throw new ArgumentException("CSV manifest content cannot be empty.", nameof(request));

        if (request.CsvBytes.Length > MaxCsvBytes)
            throw new InvalidOperationException($"CSV manifest exceeds the maximum allowed size of {MaxCsvBytes / (1024 * 1024)} MB.");

        if (string.IsNullOrWhiteSpace(request.OriginalFileName) ||
            !request.OriginalFileName.Trim().EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Only .csv distributor manifest files are supported.");
        }

        if (string.IsNullOrWhiteSpace(request.SupplierCode))
            throw new ArgumentException("SupplierCode is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.InvoiceNumber))
            throw new ArgumentException("InvoiceNumber is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.UploadedBy))
            throw new ArgumentException("UploadedBy is required.", nameof(request));

        var sha256 = Convert.ToHexString(SHA256.HashData(request.CsvBytes)).ToLowerInvariant();
        var duplicateKey = BuildBusinessDuplicateKey(
            request.SupplierCode,
            request.InvoiceNumber,
            request.InvoiceDate,
            sha256,
            request.TenantId);

        var existing = await _docIntelDb.Documents
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.BusinessDuplicateKey == duplicateKey || d.Sha256Hash == sha256, ct);

        if (existing is not null)
        {
            var existingProposal = await _docIntelDb.DocumentProposals
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.DocumentId == existing.Id, ct);

            return new DistributorManifestImportResult(
                IsDuplicate: true,
                DocumentId: existing.Id,
                ProposalId: existingProposal?.Id,
                DocumentCode: existing.DocumentCode,
                BusinessDuplicateKey: duplicateKey,
                ContentSha256: sha256,
                ValidLineCount: 0,
                WarningCount: 0,
                Warnings: [],
                Message: $"Duplicate distributor manifest already exists as '{existing.DocumentCode}'.");
        }

        var (lines, warnings, totalDataRows) = ParseManifestRows(request.CsvBytes);

        var payload = new DistributorManifestProposalPayload(
            SupplierCode: request.SupplierCode.Trim().ToUpperInvariant(),
            InvoiceNumber: request.InvoiceNumber.Trim().ToUpperInvariant(),
            InvoiceDate: request.InvoiceDate,
            TenantId: string.IsNullOrWhiteSpace(request.TenantId) ? null : request.TenantId.Trim().ToUpperInvariant(),
            ContentSha256: sha256,
            TotalRows: totalDataRows,
            ValidLineCount: lines.Count,
            Lines: lines,
            Warnings: warnings);

        var payloadJson = JsonSerializer.Serialize(payload);
        var now = _timeProvider.GetUtcNow();
        var documentCode = await GenerateNextDocumentCodeAsync(now, ct);
        var storagePath = $"manifests/{sha256[..2]}/{sha256}.csv";

        var document = DocIntelDocument.Create(
            documentCode: documentCode,
            documentType: DocumentType.PurchaseInvoice,
            originalFileName: Path.GetFileName(request.OriginalFileName.Trim()),
            contentType: "text/csv",
            fileSizeBytes: request.CsvBytes.LongLength,
            storagePath: storagePath,
            sha256Hash: sha256,
            uploadedBy: request.UploadedBy,
            uploadedAt: now,
            businessDuplicateKey: duplicateKey,
            sourceChannel: "DistributorCsvManifest",
            remarks: BuildRemarks(request.TenantId, request.Remarks));
        document.MarkNeedsReview();

        var ocrRun = OcrRun.Create(
            documentId: document.Id,
            providerName: ProviderName,
            runNumber: 1,
            startedAt: now,
            providerModel: ProviderModel);
        ocrRun.Complete(1.0m, null, now);

        var proposal = DocumentProposal.Create(
            documentId: document.Id,
            ocrRunId: ocrRun.Id,
            documentType: DocumentType.PurchaseInvoice,
            proposedPayloadJson: payloadJson,
            overallConfidence: 1.0m);

        _docIntelDb.Documents.Add(document);
        _docIntelDb.OcrRuns.Add(ocrRun);
        _docIntelDb.DocumentProposals.Add(proposal);
        await _docIntelDb.SaveChangesAsync(ct);

        return new DistributorManifestImportResult(
            IsDuplicate: false,
            DocumentId: document.Id,
            ProposalId: proposal.Id,
            DocumentCode: document.DocumentCode,
            BusinessDuplicateKey: duplicateKey,
            ContentSha256: sha256,
            ValidLineCount: lines.Count,
            WarningCount: warnings.Count,
            Warnings: warnings,
            Message: null);
    }

    private static (List<DistributorManifestLine> Lines, List<DistributorManifestRowWarning> Warnings, int TotalRows) ParseManifestRows(byte[] csvBytes)
    {
        var text = Encoding.UTF8.GetString(csvBytes);
        var rawLines = text.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries);
        if (rawLines.Length == 0)
            throw new FormatException("CSV manifest contains no header row.");

        var headers = RaintechStagingReconciler.SplitCsvLine(rawLines[0]);
        var canonicalHeaders = headers
            .Select(h => HeaderAliases.TryGetValue(h.Trim(), out var mapped) ? mapped : h.Trim())
            .ToArray();

        var lines = new List<DistributorManifestLine>();
        var warnings = new List<DistributorManifestRowWarning>();
        var totalRows = 0;

        for (var i = 1; i < rawLines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(rawLines[i]))
                continue;

            totalRows++;
            var rowNum = i + 1;
            var cols = RaintechStagingReconciler.SplitCsvLine(rawLines[i]);
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var c = 0; c < canonicalHeaders.Length; c++)
            {
                if (!row.ContainsKey(canonicalHeaders[c]))
                    row[canonicalHeaders[c]] = c < cols.Length ? cols[c] : string.Empty;
            }

            var productName = Get(row, "ProductName");
            if (string.IsNullOrWhiteSpace(productName))
            {
                warnings.Add(new DistributorManifestRowWarning(rowNum, "ProductName", "WARN_MISSING_PRODUCT", "ProductName is missing."));
                continue;
            }

            var expiryRaw = Get(row, "ExpiryDate");
            if (!TryParseExpiryDate(expiryRaw, out var expiryDate))
            {
                warnings.Add(new DistributorManifestRowWarning(rowNum, "ExpiryDate", "WARN_INVALID_EXPIRY", $"Unrecognized expiry date '{expiryRaw}'."));
            }
            else if (expiryDate is null)
            {
                warnings.Add(new DistributorManifestRowWarning(rowNum, "ExpiryDate", "WARN_MISSING_EXPIRY", "ExpiryDate is blank."));
            }

            var qtyRaw = Get(row, "Quantity");
            decimal qty = 0m;
            if (!decimal.TryParse(qtyRaw, NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out qty) || qty <= 0m)
            {
                warnings.Add(new DistributorManifestRowWarning(rowNum, "Quantity", "WARN_INVALID_QTY", $"Quantity '{qtyRaw}' must be a positive number."));
                continue;
            }

            var freeQty = ParseOptionalDecimal(Get(row, "FreeQuantity"), rowNum, "FreeQuantity", warnings) ?? 0m;
            if (freeQty < 0m)
            {
                warnings.Add(new DistributorManifestRowWarning(rowNum, "FreeQuantity", "WARN_NEGATIVE_FREE_QTY", "FreeQuantity cannot be negative."));
                freeQty = 0m;
            }

            var mrp = ParseOptionalDecimal(Get(row, "Mrp"), rowNum, "Mrp", warnings);
            var ptr = ParseOptionalDecimal(Get(row, "PtrRate"), rowNum, "PtrRate", warnings);
            var gst = ParseOptionalDecimal(Get(row, "GstPercent"), rowNum, "GstPercent", warnings);
            if (gst is < 0m or > 28m)
            {
                warnings.Add(new DistributorManifestRowWarning(rowNum, "GstPercent", "WARN_INVALID_GST", $"GST % '{gst}' is outside 0..28."));
                gst = null;
            }

            lines.Add(new DistributorManifestLine(
                RowNumber: rowNum,
                ProductName: productName.Trim(),
                BatchNumber: NullIfBlank(Get(row, "BatchNumber")),
                ExpiryDate: expiryDate,
                Quantity: qty,
                FreeQuantity: freeQty,
                PackSize: NullIfBlank(Get(row, "PackSize")),
                Mrp: mrp,
                PtrRate: ptr,
                GstPercent: gst,
                HsnCode: NullIfBlank(Get(row, "HsnCode"))));
        }

        return (lines, warnings, totalRows);
    }

    private static decimal? ParseOptionalDecimal(
        string? raw,
        int rowNum,
        string field,
        List<DistributorManifestRowWarning> warnings)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        if (decimal.TryParse(raw.Trim(), NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed))
            return parsed;

        warnings.Add(new DistributorManifestRowWarning(rowNum, field, "WARN_INVALID_DECIMAL", $"Invalid numeric value '{raw}'."));
        return null;
    }

    private static string? Get(IReadOnlyDictionary<string, string> row, string key) =>
        row.TryGetValue(key, out var val) ? val.Trim() : null;

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? BuildRemarks(string? tenantId, string? remarks)
    {
        var prefix = string.IsNullOrWhiteSpace(tenantId) ? null : $"[Tenant:{tenantId.Trim().ToUpperInvariant()}]";
        if (prefix is null)
            return NullIfBlank(remarks);

        return string.IsNullOrWhiteSpace(remarks) ? prefix : $"{prefix} {remarks.Trim()}";
    }

    private async Task<string> GenerateNextDocumentCodeAsync(DateTimeOffset now, CancellationToken ct)
    {
        var prefix = $"DOC-{now:yyyyMMdd}-";
        var existingCodes = await _docIntelDb.Documents
            .AsNoTracking()
            .Where(d => d.DocumentCode.StartsWith(prefix))
            .Select(d => d.DocumentCode)
            .ToListAsync(ct);

        var maxSeq = 0;
        foreach (var code in existingCodes)
        {
            if (code.Length > prefix.Length && int.TryParse(code[prefix.Length..], out var seq) && seq > maxSeq)
                maxSeq = seq;
        }

        return $"{prefix}{(maxSeq + 1):D4}";
    }
}
