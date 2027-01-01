using Chandanala.ERP.Application.Abstractions.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Medicines.Services;

/// <summary>
/// Editable draft target representing the Medicine Master form state when applying an auto-fill suggestion.
/// Never persists directly to the database.
/// </summary>
public sealed class MedicineAutoFillDraftTarget
{
    public string BrandName { get; set; } = string.Empty;
    public string? HsnCode { get; set; }
    public decimal GstPercent { get; set; }
    public Guid ManufacturerId { get; set; }
    public string QuickManufacturerName { get; set; } = string.Empty;
    public Guid? PackSizeId { get; set; }
}

/// <summary>
/// Outcome of applying an <see cref="MedicineAutoFillResult"/> to an editable draft form.
/// </summary>
public sealed record MedicineAutoFillApplyOutcome(
    bool ManufacturerMatched,
    bool ManufacturerPrefilledForQuickAdd,
    bool PackSizeMatched);

/// <summary>
/// Pure helper applying an auto-fill suggestion as editable draft values without wiping
/// fields the user already typed when the suggestion carries null/empty optional values.
/// </summary>
public static class MedicineAutoFillDraftApplier
{
    public static string ResolveGenericName(string? genericName, string? brandName) =>
        string.IsNullOrWhiteSpace(genericName)
            ? (string.IsNullOrWhiteSpace(brandName) ? string.Empty : brandName.Trim())
            : genericName.Trim();

    public static MedicineAutoFillApplyOutcome Apply(
        MedicineAutoFillDraftTarget target,
        MedicineAutoFillResult suggestion,
        IReadOnlyList<(Guid Id, string Name)> existingManufacturers,
        IReadOnlyList<(Guid Id, string Name)> existingPackSizes)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(suggestion);
        ArgumentNullException.ThrowIfNull(existingManufacturers);
        ArgumentNullException.ThrowIfNull(existingPackSizes);

        if (!string.IsNullOrWhiteSpace(suggestion.ProductName))
        {
            target.BrandName = suggestion.ProductName.Trim();
        }

        if (!string.IsNullOrWhiteSpace(suggestion.HsnCode))
        {
            target.HsnCode = suggestion.HsnCode.Trim();
        }

        if (suggestion.GstPercent.HasValue)
        {
            target.GstPercent = suggestion.GstPercent.Value;
        }

        var manufacturerMatched = false;
        var manufacturerPrefilled = false;
        if (!string.IsNullOrWhiteSpace(suggestion.ManufacturerName))
        {
            var mfgName = suggestion.ManufacturerName.Trim();
            var match = existingManufacturers.FirstOrDefault(m =>
                string.Equals(m.Name?.Trim(), mfgName, StringComparison.OrdinalIgnoreCase));

            if (match.Id != Guid.Empty)
            {
                target.ManufacturerId = match.Id;
                target.QuickManufacturerName = string.Empty;
                manufacturerMatched = true;
            }
            else
            {
                target.QuickManufacturerName = mfgName;
                manufacturerPrefilled = true;
            }
        }

        var packSizeMatched = false;
        if (!string.IsNullOrWhiteSpace(suggestion.PackSize))
        {
            var packName = suggestion.PackSize.Trim();
            var packMatch = existingPackSizes.FirstOrDefault(p =>
                string.Equals(p.Name?.Trim(), packName, StringComparison.OrdinalIgnoreCase));

            if (packMatch.Id != Guid.Empty)
            {
                target.PackSizeId = packMatch.Id;
                packSizeMatched = true;
            }
        }

        return new MedicineAutoFillApplyOutcome(
            ManufacturerMatched: manufacturerMatched,
            ManufacturerPrefilledForQuickAdd: manufacturerPrefilled,
            PackSizeMatched: packSizeMatched);
    }
}

/// <summary>
/// Read-only default <see cref="IMedicineAutoFillProvider"/> backed by <see cref="ICatalogDbContext"/>.
/// Returns up to 8 distinct editable suggestions using <c>AsNoTracking()</c>.
/// </summary>
public sealed class LocalCatalogMedicineAutoFillProvider : IMedicineAutoFillProvider
{
    public const string DefaultProviderName = "LocalCatalog";
    public const int DefaultMinQueryLength = 2;
    public const int DefaultMaxResults = 8;

    private readonly ICatalogDbContext _catalogDb;

    public LocalCatalogMedicineAutoFillProvider(ICatalogDbContext catalogDb)
    {
        ArgumentNullException.ThrowIfNull(catalogDb);
        _catalogDb = catalogDb;
    }

    public string ProviderName => DefaultProviderName;

    public async Task<IReadOnlyList<MedicineAutoFillResult>> SearchAsync(
        string query,
        int maxResults = DefaultMaxResults,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(query) || maxResults <= 0)
            return [];

        var needle = query.Trim();
        if (needle.Length < DefaultMinQueryLength)
            return [];

        var cap = Math.Min(maxResults, DefaultMaxResults);
        var needleLower = needle.ToLowerInvariant();

        var matches = await _catalogDb.Medicines
            .AsNoTracking()
            .Where(m =>
                m.BrandName.ToLower().Contains(needleLower) ||
                m.GenericName.ToLower().Contains(needleLower) ||
                (m.HsnCode != null && m.HsnCode.ToLower().Contains(needleLower)))
            .Select(m => new
            {
                m.MedicineCode,
                m.BrandName,
                m.HsnCode,
                m.GstPercent,
                m.ManufacturerId,
                m.PackSizeId
            })
            .ToListAsync(cancellationToken);

        if (matches.Count == 0)
            return [];

        var manufacturerIds = matches
            .Select(m => m.ManufacturerId)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        var packSizeIds = matches
            .Where(m => m.PackSizeId.HasValue && m.PackSizeId.Value != Guid.Empty)
            .Select(m => m.PackSizeId!.Value)
            .Distinct()
            .ToList();

        var manufacturersById = manufacturerIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _catalogDb.Manufacturers
                .AsNoTracking()
                .Where(m => manufacturerIds.Contains(m.Id))
                .ToDictionaryAsync(m => m.Id, m => m.Name, cancellationToken);

        var packSizesById = packSizeIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _catalogDb.PackSizes
                .AsNoTracking()
                .Where(p => packSizeIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, p => p.DisplayName, cancellationToken);

        var candidates = matches.Select(m => new MedicineAutoFillResult(
            ProviderName: DefaultProviderName,
            ExternalProductId: CleanOptional(m.MedicineCode),
            ProductName: m.BrandName.Trim(),
            HsnCode: CleanOptional(m.HsnCode),
            ManufacturerName: manufacturersById.TryGetValue(m.ManufacturerId, out var mfg)
                ? CleanOptional(mfg)
                : null,
            GstPercent: m.GstPercent > 0m ? m.GstPercent : null,
            PackSize: m.PackSizeId.HasValue && packSizesById.TryGetValue(m.PackSizeId.Value, out var pack)
                ? CleanOptional(pack)
                : null));

        return RankAndSelect(candidates, needle, cap);
    }

    public static IReadOnlyList<MedicineAutoFillResult> RankAndSelect(
        IEnumerable<MedicineAutoFillResult> candidates,
        string query,
        int maxResults = DefaultMaxResults)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        if (string.IsNullOrWhiteSpace(query) || maxResults <= 0)
            return [];

        var needle = query.Trim();
        if (needle.Length < DefaultMinQueryLength)
            return [];

        var cap = Math.Min(maxResults, DefaultMaxResults);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var filtered = new List<MedicineAutoFillResult>();
        foreach (var item in candidates)
        {
            if (string.IsNullOrWhiteSpace(item.ProductName))
                continue;

            var nameMatch = item.ProductName.Contains(needle, StringComparison.OrdinalIgnoreCase);
            var hsnMatch = !string.IsNullOrWhiteSpace(item.HsnCode) &&
                           item.HsnCode.Contains(needle, StringComparison.OrdinalIgnoreCase);
            var mfgMatch = !string.IsNullOrWhiteSpace(item.ManufacturerName) &&
                           item.ManufacturerName.Contains(needle, StringComparison.OrdinalIgnoreCase);

            if (!nameMatch && !hsnMatch && !mfgMatch)
                continue;

            filtered.Add(item);
        }

        var ordered = filtered
            .OrderByDescending(i => i.ProductName.StartsWith(needle, StringComparison.OrdinalIgnoreCase))
            .ThenBy(i => i.ProductName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.ProviderName, StringComparer.OrdinalIgnoreCase);

        var results = new List<MedicineAutoFillResult>(cap);
        foreach (var item in ordered)
        {
            var key = item.ProductName.Trim();
            if (!seen.Add(key))
                continue;

            results.Add(item);
            if (results.Count >= cap)
                break;
        }

        return results;
    }

    private static string? CleanOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
