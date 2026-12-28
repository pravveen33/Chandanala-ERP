namespace Chandanala.ERP.Application.Medicines.Services;

public sealed record MedicineDuplicateCandidate(
    Guid Id,
    string MedicineCode,
    string BrandName,
    string? Barcode,
    Guid ManufacturerId,
    string? Strength,
    Guid DosageFormId,
    Guid? PackSizeId);

public sealed record MedicineDuplicateCheckResult(
    MedicineDuplicateCandidate? BarcodeMatch,
    IReadOnlyList<MedicineDuplicateCandidate> CompositeMatches)
{
    public bool HasHardBlock => BarcodeMatch is not null;

    public bool HasWarnings => CompositeMatches.Count > 0;
}

public static class MedicineDuplicateDetector
{
    public static MedicineDuplicateCheckResult Detect(
        MedicineDuplicateCandidate candidate,
        IEnumerable<MedicineDuplicateCandidate> existing,
        Guid? excludeMedicineId = null)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(existing);

        var normalizedBarcode = NormalizeText(candidate.Barcode);
        var normalizedBrand = NormalizeText(candidate.BrandName);
        var normalizedStrength = NormalizeText(candidate.Strength);

        MedicineDuplicateCandidate? barcodeMatch = null;
        var compositeMatches = new List<MedicineDuplicateCandidate>();

        foreach (var item in existing)
        {
            if (excludeMedicineId.HasValue && item.Id == excludeMedicineId.Value)
            {
                continue;
            }

            if (barcodeMatch is null &&
                normalizedBarcode.Length > 0 &&
                string.Equals(NormalizeText(item.Barcode), normalizedBarcode, StringComparison.OrdinalIgnoreCase))
            {
                barcodeMatch = item;
            }

            if (normalizedBrand.Length > 0 &&
                item.ManufacturerId == candidate.ManufacturerId &&
                item.DosageFormId == candidate.DosageFormId &&
                item.PackSizeId == candidate.PackSizeId &&
                string.Equals(NormalizeText(item.BrandName), normalizedBrand, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(NormalizeText(item.Strength), normalizedStrength, StringComparison.OrdinalIgnoreCase))
            {
                compositeMatches.Add(item);
            }
        }

        return new MedicineDuplicateCheckResult(barcodeMatch, compositeMatches);
    }

    public static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return string.Join(
            ' ',
            value.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
