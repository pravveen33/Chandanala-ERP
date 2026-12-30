using Chandanala.ERP.Application.Medicines.Services;

namespace Chandanala.ERP.Application.Mdm;

/// <summary>
/// Read-only draft suggestion extracted from legacy Raintech CSV exports for Medicine Master auto-fill.
/// Never auto-persists to CatalogDbContext.Medicines or Manufacturers.
/// </summary>
public sealed record RaintechProductCatalogDraft(
    string? ExternalProductId,
    string ProductName,
    string? HsnCode,
    string? ManufacturerName,
    decimal? GstPercent,
    string? PackSize,
    string SourceFiscalYear,
    string SourceFile);

/// <summary>
/// Pure read-only mapper converting Raintech Purchase_Details / optional item-master CSV files
/// into deduplicated, editable <see cref="RaintechProductCatalogDraft"/> entries.
/// </summary>
public static class RaintechProductCatalogDraftMapper
{
    public const string DefaultPurchaseDetailsFileName = "Purchase_Details.csv";

    private static readonly string[] ProductIdAliases =
        ["ProductID", "ProductId", "ProductCode", "ProdCode", "ItemCode", "ITEM_CODE"];

    private static readonly string[] ProductNameAliases =
        ["ProductName", "ProdName", "ItemName", "ITEM_NAME", "PRODNAME"];

    private static readonly string[] HsnAliases =
        ["HSN", "HSNCode", "HsnCode", "HSN_CODE"];

    private static readonly string[] ManufacturerAliases =
        ["Company", "CompanyName", "Manufacturer", "ManufacturerName", "Mfg", "Mfr"];

    private static readonly string[] GstPercentAliases =
        ["GST", "GST%", "GSTPercent", "GstPercent", "GSTPer", "GST_Percent", "GSTRate", "GST_Rate", "TaxPercent", "TaxPer", "Tax%", "TaxRate"];

    private static readonly string[] IgstPercentAliases =
        ["IGSTPer", "IGST%", "IGSTPercent", "IGST_Per"];

    private static readonly string[] CgstPercentAliases =
        ["CGSTPer", "CGST%", "CGSTPercent", "CGST_Per"];

    private static readonly string[] SgstPercentAliases =
        ["SGSTPer", "SGST%", "SGSTPercent", "SGST_Per"];

    private static readonly string[] PackSizeAliases =
        ["Pack", "PackSize", "Packing", "PACK_SIZE"];

    public static IReadOnlyList<RaintechProductCatalogDraft> MapFromCsv(
        string csvContent,
        string sourceFiscalYear,
        string sourceFile,
        LegacyErpSourceType sourceType = LegacyErpSourceType.Raintech)
    {
        ArgumentNullException.ThrowIfNull(csvContent);

        var fy = string.IsNullOrWhiteSpace(sourceFiscalYear) ? "UNKNOWN" : sourceFiscalYear.Trim();
        var file = string.IsNullOrWhiteSpace(sourceFile) ? DefaultPurchaseDetailsFileName : Path.GetFileName(sourceFile.Trim());

        var lines = csvContent.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length <= 1)
            return [];

        var headers = RaintechStagingReconciler.SplitCsvLine(lines[0]);
        var profile = ErpMergeProfileRegistry.Get(sourceType);
        var headerMap = profile.NormalizeHeaders(file, headers);

        var drafts = new List<RaintechProductCatalogDraft>(Math.Max(0, lines.Length - 1));
        for (var i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
                continue;

            var cols = RaintechStagingReconciler.SplitCsvLine(lines[i]);
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var c = 0; c < headers.Length; c++)
            {
                row[headers[c]] = c < cols.Length ? cols[c] : string.Empty;
            }

            var productName = CleanOptional(GetMappedValue(row, headerMap, ProductNameAliases));
            if (productName is null)
                continue;

            drafts.Add(new RaintechProductCatalogDraft(
                ExternalProductId: CleanOptional(GetMappedValue(row, headerMap, ProductIdAliases)),
                ProductName: productName,
                HsnCode: CleanOptional(GetMappedValue(row, headerMap, HsnAliases)),
                ManufacturerName: CleanOptional(GetMappedValue(row, headerMap, ManufacturerAliases)),
                GstPercent: ResolveOptionalGstPercent(row, headerMap),
                PackSize: CleanOptional(GetMappedValue(row, headerMap, PackSizeAliases)),
                SourceFiscalYear: fy,
                SourceFile: file));
        }

        return drafts;
    }

    public static IReadOnlyList<RaintechProductCatalogDraft> MapFromFile(
        string filePath,
        string sourceFiscalYear,
        LegacyErpSourceType sourceType = LegacyErpSourceType.Raintech)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("File path is required.", nameof(filePath));

        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var reader = new StreamReader(stream);
        var content = reader.ReadToEnd();

        return MapFromCsv(content, sourceFiscalYear, Path.GetFileName(filePath), sourceType);
    }

    public static IReadOnlyList<RaintechProductCatalogDraft> MapFromFiscalYearDirectories(
        IEnumerable<(string DirectoryPath, string FiscalYear)> fiscalYears,
        string? optionalItemMasterFileName = null,
        LegacyErpSourceType sourceType = LegacyErpSourceType.Raintech)
    {
        ArgumentNullException.ThrowIfNull(fiscalYears);

        var allDrafts = new List<RaintechProductCatalogDraft>();
        foreach (var (directoryPath, fiscalYear) in fiscalYears)
        {
            if (string.IsNullOrWhiteSpace(directoryPath) || !Directory.Exists(directoryPath))
                continue;

            var purchaseDetailsPath = Path.Combine(directoryPath, DefaultPurchaseDetailsFileName);
            if (File.Exists(purchaseDetailsPath))
            {
                allDrafts.AddRange(MapFromFile(purchaseDetailsPath, fiscalYear, sourceType));
            }

            if (!string.IsNullOrWhiteSpace(optionalItemMasterFileName))
            {
                var itemMasterPath = Path.Combine(directoryPath, optionalItemMasterFileName);
                if (File.Exists(itemMasterPath))
                {
                    allDrafts.AddRange(MapFromFile(itemMasterPath, fiscalYear, sourceType));
                }
            }
        }

        return Deduplicate(allDrafts);
    }

    /// <summary>
    /// Deduplicates drafts by normalized ProductName (case-insensitive, collapsed whitespace).
    /// Prefers the most recent fiscal year; breaks ties by highest count of populated optional fields.
    /// </summary>
    public static IReadOnlyList<RaintechProductCatalogDraft> Deduplicate(
        IEnumerable<RaintechProductCatalogDraft> drafts)
    {
        ArgumentNullException.ThrowIfNull(drafts);

        var bestByName = new Dictionary<string, RaintechProductCatalogDraft>(StringComparer.OrdinalIgnoreCase);
        foreach (var draft in drafts)
        {
            if (string.IsNullOrWhiteSpace(draft.ProductName))
                continue;

            var key = NormalizeProductNameKey(draft.ProductName);
            if (!bestByName.TryGetValue(key, out var existing) || IsBetterCandidate(draft, existing))
            {
                bestByName[key] = draft;
            }
        }

        return bestByName.Values
            .OrderBy(d => d.ProductName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.ExternalProductId, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool IsBetterCandidate(RaintechProductCatalogDraft candidate, RaintechProductCatalogDraft current)
    {
        var fyComparison = CompareFiscalYear(candidate.SourceFiscalYear, current.SourceFiscalYear);
        if (fyComparison != 0)
            return fyComparison > 0;

        var populatedComparison = CountPopulatedFields(candidate).CompareTo(CountPopulatedFields(current));
        if (populatedComparison != 0)
            return populatedComparison > 0;

        return false;
    }

    private static int CompareFiscalYear(string left, string right)
    {
        var leftYear = ExtractStartYear(left);
        var rightYear = ExtractStartYear(right);

        if (leftYear.HasValue && rightYear.HasValue && leftYear.Value != rightYear.Value)
            return leftYear.Value.CompareTo(rightYear.Value);

        return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static int? ExtractStartYear(string fiscalYear)
    {
        if (string.IsNullOrWhiteSpace(fiscalYear))
            return null;

        for (var i = 0; i <= fiscalYear.Length - 4; i++)
        {
            if (char.IsDigit(fiscalYear[i]) &&
                char.IsDigit(fiscalYear[i + 1]) &&
                char.IsDigit(fiscalYear[i + 2]) &&
                char.IsDigit(fiscalYear[i + 3]))
            {
                if (int.TryParse(fiscalYear.AsSpan(i, 4), out var year) && year is >= 1900 and <= 2999)
                    return year;
            }
        }

        return null;
    }

    private static int CountPopulatedFields(RaintechProductCatalogDraft draft)
    {
        var count = 0;
        if (!string.IsNullOrWhiteSpace(draft.ExternalProductId)) count++;
        if (!string.IsNullOrWhiteSpace(draft.HsnCode)) count++;
        if (!string.IsNullOrWhiteSpace(draft.ManufacturerName)) count++;
        if (draft.GstPercent.HasValue) count++;
        if (!string.IsNullOrWhiteSpace(draft.PackSize)) count++;
        return count;
    }

    private static string NormalizeProductNameKey(string value)
    {
        var parts = value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return string.Join(' ', parts).ToUpperInvariant();
    }

    private static string? CleanOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static decimal? ResolveOptionalGstPercent(
        IReadOnlyDictionary<string, string> row,
        IReadOnlyDictionary<string, string> headerMap)
    {
        var direct = ParseOptionalGstPercent(GetMappedValue(row, headerMap, GstPercentAliases));
        if (direct.HasValue)
            return direct;

        var igst = ParseOptionalGstPercent(GetMappedValue(row, headerMap, IgstPercentAliases));
        if (igst.HasValue && igst.Value > 0m)
            return igst;

        var cgst = ParseOptionalGstPercent(GetMappedValue(row, headerMap, CgstPercentAliases));
        var sgst = ParseOptionalGstPercent(GetMappedValue(row, headerMap, SgstPercentAliases));
        if (cgst.HasValue || sgst.HasValue)
        {
            var total = (cgst ?? 0m) + (sgst ?? 0m);
            return total is >= 0m and <= 100m ? total : null;
        }

        return null;
    }

    private static decimal? ParseOptionalGstPercent(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var cleaned = value.Trim().TrimEnd('%').Trim();
        if (cleaned.Length == 0)
            return null;

        if (!decimal.TryParse(
                cleaned,
                System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture,
                out var parsed))
        {
            return null;
        }

        return parsed is >= 0m and <= 100m ? parsed : null;
    }

    private static string? GetMappedValue(
        IReadOnlyDictionary<string, string> row,
        IReadOnlyDictionary<string, string> headerMap,
        params string[] candidateNames)
    {
        foreach (var candidate in candidateNames)
        {
            if (row.TryGetValue(candidate, out var direct) && !string.IsNullOrWhiteSpace(direct))
                return direct;
        }

        foreach (var (raw, canonical) in headerMap)
        {
            foreach (var candidate in candidateNames)
            {
                if (string.Equals(canonical, candidate, StringComparison.OrdinalIgnoreCase) &&
                    row.TryGetValue(raw, out var val) &&
                    !string.IsNullOrWhiteSpace(val))
                {
                    return val;
                }
            }
        }

        return null;
    }
}

/// <summary>
/// Read-only <see cref="IMedicineAutoFillProvider"/> backed by deduplicated Raintech catalog drafts.
/// Returns editable suggestions without ever persisting to live catalog tables.
/// </summary>
public sealed class RaintechDraftAutoFillProvider : IMedicineAutoFillProvider
{
    public const string DefaultProviderName = "RaintechDraft";

    private readonly IReadOnlyList<RaintechProductCatalogDraft> _drafts;

    public RaintechDraftAutoFillProvider(IEnumerable<RaintechProductCatalogDraft> drafts)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        _drafts = RaintechProductCatalogDraftMapper.Deduplicate(drafts);
    }

    public string ProviderName => DefaultProviderName;

    public Task<IReadOnlyList<MedicineAutoFillResult>> SearchAsync(
        string query,
        int maxResults = 10,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(query) || maxResults <= 0)
            return Task.FromResult<IReadOnlyList<MedicineAutoFillResult>>([]);

        var needle = query.Trim();
        var results = _drafts
            .Where(d =>
                d.ProductName.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(d.HsnCode) && d.HsnCode.Contains(needle, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(d.ManufacturerName) && d.ManufacturerName.Contains(needle, StringComparison.OrdinalIgnoreCase)))
            .Take(maxResults)
            .Select(d => new MedicineAutoFillResult(
                ProviderName: ProviderName,
                ExternalProductId: d.ExternalProductId,
                ProductName: d.ProductName,
                HsnCode: d.HsnCode,
                ManufacturerName: d.ManufacturerName,
                GstPercent: d.GstPercent,
                PackSize: d.PackSize,
                SourceFiscalYear: d.SourceFiscalYear,
                SourceFile: d.SourceFile))
            .ToList();

        return Task.FromResult<IReadOnlyList<MedicineAutoFillResult>>(results);
    }
}
