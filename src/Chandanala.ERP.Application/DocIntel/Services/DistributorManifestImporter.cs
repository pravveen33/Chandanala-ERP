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
using ClosedXML.Excel;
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

    Task<DistributorManifestImportResult> ImportManifestAsync(
        DistributorManifestImportRequest request,
        CancellationToken ct = default);
}

/// <summary>
/// Deterministic, zero-token CSV/XLSX distributor manifest importer.
/// Creates a <see cref="DocIntelDocument"/>, synthetic <see cref="OcrRun"/> (<c>DeterministicManifestImporter</c>),
/// and <see cref="DocumentProposal"/> (<see cref="ProposalStatus.DraftProposal"/>) for human review.
/// Never auto-posts to Batch, Stock, Purchase, or Finance GL tables.
/// </summary>
public sealed class DistributorManifestImporter : IDistributorManifestImporter
{
    public const string ProviderName = "DeterministicManifestImporter";
    public const string ProviderModel = "zero-token-csv-v1";
    public const string XlsxProviderModel = "zero-token-xlsx-v1";
    public const int MaxCsvBytes = 10 * 1024 * 1024;
    public const int MaxManifestRows = 5_000;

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

    public Task<DistributorManifestImportResult> ImportCsvAsync(
        DistributorManifestImportRequest request,
        CancellationToken ct = default) =>
        ImportManifestAsync(request, ct);

    public async Task<DistributorManifestImportResult> ImportManifestAsync(
        DistributorManifestImportRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await _moduleToggleService.EnsureEnabledAsync(ModuleToggleCatalog.D9OptionalAI, ct);
        await _moduleToggleService.EnsureEnabledAsync(ModuleToggleCatalog.DocIntel, ct);

        if (request.CsvBytes is null || request.CsvBytes.Length == 0)
            throw new ArgumentException("Manifest content cannot be empty.", nameof(request));

        if (request.CsvBytes.Length > MaxCsvBytes)
            throw new InvalidOperationException($"Manifest exceeds the maximum allowed size of {MaxCsvBytes / (1024 * 1024)} MB.");

        var extension = string.IsNullOrWhiteSpace(request.OriginalFileName)
            ? string.Empty
            : Path.GetExtension(request.OriginalFileName.Trim()).ToLowerInvariant();

        if (extension is not (".csv" or ".xlsx"))
        {
            throw new InvalidOperationException("Only .csv and .xlsx distributor manifest files are supported.");
        }

        if (string.IsNullOrWhiteSpace(request.SupplierCode))
            throw new ArgumentException("SupplierCode is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.InvoiceNumber))
            throw new ArgumentException("InvoiceNumber is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.UploadedBy))
            throw new ArgumentException("UploadedBy is required.", nameof(request));

        var isXlsx = extension == ".xlsx";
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

        var (lines, warnings, totalDataRows) = isXlsx
            ? ParseXlsxManifestRows(request.CsvBytes)
            : ParseCsvManifestRows(request.CsvBytes);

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
        var storagePath = $"manifests/{sha256[..2]}/{sha256}{extension}";
        var contentType = isXlsx
            ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
            : "text/csv";
        var sourceChannel = isXlsx ? "DistributorXlsxManifest" : "DistributorCsvManifest";
        var providerModel = isXlsx ? XlsxProviderModel : ProviderModel;

        var document = DocIntelDocument.Create(
            documentCode: documentCode,
            documentType: DocumentType.PurchaseInvoice,
            originalFileName: Path.GetFileName(request.OriginalFileName.Trim()),
            contentType: contentType,
            fileSizeBytes: request.CsvBytes.LongLength,
            storagePath: storagePath,
            sha256Hash: sha256,
            uploadedBy: request.UploadedBy,
            uploadedAt: now,
            businessDuplicateKey: duplicateKey,
            sourceChannel: sourceChannel,
            remarks: BuildRemarks(request.TenantId, request.Remarks));
        document.MarkNeedsReview();

        var ocrRun = OcrRun.Create(
            documentId: document.Id,
            providerName: ProviderName,
            runNumber: 1,
            startedAt: now,
            providerModel: providerModel);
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

    private static (List<DistributorManifestLine> Lines, List<DistributorManifestRowWarning> Warnings, int TotalRows) ParseCsvManifestRows(byte[] csvBytes)
    {
        var text = Encoding.UTF8.GetString(csvBytes);
        var rawLines = text.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries);
        if (rawLines.Length == 0)
            throw new FormatException("CSV manifest contains no header row.");

        var headers = RaintechStagingReconciler.SplitCsvLine(rawLines[0]);
        var canonicalHeaders = MapCanonicalHeaders(headers);

        var lines = new List<DistributorManifestLine>();
        var warnings = new List<DistributorManifestRowWarning>();
        var totalRows = 0;

        for (var i = 1; i < rawLines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(rawLines[i]))
                continue;

            totalRows++;
            if (totalRows > MaxManifestRows)
                throw new InvalidOperationException($"Manifest exceeds the maximum allowed row count of {MaxManifestRows}.");

            var rowNum = i + 1;
            var cols = RaintechStagingReconciler.SplitCsvLine(rawLines[i]);
            var row = BuildRowDictionary(canonicalHeaders, cols);
            ParseCanonicalRow(row, rowNum, lines, warnings);
        }

        return (lines, warnings, totalRows);
    }

    private static (List<DistributorManifestLine> Lines, List<DistributorManifestRowWarning> Warnings, int TotalRows) ParseXlsxManifestRows(byte[] xlsxBytes)
    {
        using var stream = new MemoryStream(xlsxBytes, writable: false);
        using var workbook = new XLWorkbook(stream);

        var worksheet = workbook.Worksheets.FirstOrDefault(ws => ws.RangeUsed() is not null);
        if (worksheet is null)
            throw new FormatException("XLSX manifest contains no non-empty worksheets.");

        var usedRange = worksheet.RangeUsed()!;
        var headerRow = usedRange.FirstRowUsed();
        if (headerRow is null)
            throw new FormatException("XLSX manifest contains no header row.");

        var firstCol = usedRange.FirstColumn().ColumnNumber();
        var lastCol = usedRange.LastColumn().ColumnNumber();
        var colCount = lastCol - firstCol + 1;

        var rawHeaders = new string[colCount];
        for (var c = 0; c < colCount; c++)
        {
            var cell = worksheet.Cell(headerRow.RowNumber(), firstCol + c);
            rawHeaders[c] = cell.GetFormattedString(CultureInfo.InvariantCulture).Trim();
        }

        var canonicalHeaders = MapCanonicalHeaders(rawHeaders);
        var lines = new List<DistributorManifestLine>();
        var warnings = new List<DistributorManifestRowWarning>();
        var totalRows = 0;

        foreach (var wsRow in usedRange.RowsUsed())
        {
            var rowNum = wsRow.RowNumber();
            if (rowNum <= headerRow.RowNumber())
                continue;

            var cols = new string[colCount];
            var hasAnyValue = false;
            var rowWarnings = new List<DistributorManifestRowWarning>();

            for (var c = 0; c < colCount; c++)
            {
                var cell = worksheet.Cell(rowNum, firstCol + c);
                var fieldName = c < canonicalHeaders.Length && !string.IsNullOrWhiteSpace(canonicalHeaders[c])
                    ? canonicalHeaders[c]
                    : $"Column{firstCol + c}";
                var value = ReadXlsxCellValue(cell, rowNum, fieldName, rowWarnings);
                cols[c] = value;
                if (!string.IsNullOrWhiteSpace(value))
                    hasAnyValue = true;
            }

            if (!hasAnyValue && rowWarnings.Count == 0)
                continue;

            totalRows++;
            if (totalRows > MaxManifestRows)
                throw new InvalidOperationException($"Manifest exceeds the maximum allowed row count of {MaxManifestRows}.");

            warnings.AddRange(rowWarnings);
            var row = BuildRowDictionary(canonicalHeaders, cols);
            ParseCanonicalRow(row, rowNum, lines, warnings);
        }

        return (lines, warnings, totalRows);
    }

    private static string ReadXlsxCellValue(
        IXLCell cell,
        int rowNum,
        string fieldName,
        List<DistributorManifestRowWarning> warnings)
    {
        if (cell.IsEmpty())
            return string.Empty;

        if (cell.HasFormula)
        {
            var cached = cell.CachedValue;
            if (cached.IsBlank)
                return string.Empty;
            if (cached.IsError)
            {
                warnings.Add(new DistributorManifestRowWarning(
                    rowNum,
                    fieldName,
                    "WARN_FORMULA_ERROR",
                    $"Formula cell error '{cached.GetError()}' could not be read."));
                return string.Empty;
            }
            if (cached.IsDateTime)
                return cached.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (cached.IsNumber)
                return cached.GetNumber().ToString("0.########", CultureInfo.InvariantCulture);
            if (cached.IsBoolean)
                return cached.GetBoolean().ToString(CultureInfo.InvariantCulture);
            return cached.ToString(CultureInfo.InvariantCulture).Trim();
        }

        return cell.DataType switch
        {
            XLDataType.Error => EmitFormulaErrorAndReturnEmpty(cell, rowNum, fieldName, warnings),
            XLDataType.DateTime => cell.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            XLDataType.Number => cell.GetDouble().ToString("0.########", CultureInfo.InvariantCulture),
            XLDataType.Boolean => cell.GetBoolean().ToString(CultureInfo.InvariantCulture),
            _ => cell.GetFormattedString(CultureInfo.InvariantCulture).Trim()
        };
    }

    private static string EmitFormulaErrorAndReturnEmpty(
        IXLCell cell,
        int rowNum,
        string fieldName,
        List<DistributorManifestRowWarning> warnings)
    {
        warnings.Add(new DistributorManifestRowWarning(
            rowNum,
            fieldName,
            "WARN_CELL_ERROR",
            $"Cell error '{cell.GetError()}' could not be read."));
        return string.Empty;
    }

    private static string[] MapCanonicalHeaders(IReadOnlyList<string> headers) =>
        headers
            .Select(h => HeaderAliases.TryGetValue(h.Trim(), out var mapped) ? mapped : h.Trim())
            .ToArray();

    private static Dictionary<string, string> BuildRowDictionary(string[] canonicalHeaders, IReadOnlyList<string> cols)
    {
        var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var c = 0; c < canonicalHeaders.Length; c++)
        {
            if (!string.IsNullOrWhiteSpace(canonicalHeaders[c]) && !row.ContainsKey(canonicalHeaders[c]))
                row[canonicalHeaders[c]] = c < cols.Count ? cols[c] : string.Empty;
        }
        return row;
    }

    private static void ParseCanonicalRow(
        IReadOnlyDictionary<string, string> row,
        int rowNum,
        List<DistributorManifestLine> lines,
        List<DistributorManifestRowWarning> warnings)
    {
        var productName = Get(row, "ProductName");
        if (string.IsNullOrWhiteSpace(productName))
        {
            warnings.Add(new DistributorManifestRowWarning(rowNum, "ProductName", "WARN_MISSING_PRODUCT", "ProductName is missing."));
            return;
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
        if (!decimal.TryParse(qtyRaw, NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var qty) || qty <= 0m)
        {
            warnings.Add(new DistributorManifestRowWarning(rowNum, "Quantity", "WARN_INVALID_QTY", $"Quantity '{qtyRaw}' must be a positive number."));
            return;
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
