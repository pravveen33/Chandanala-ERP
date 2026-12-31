using System.Security.Cryptography;

namespace Chandanala.ERP.Application.Mdm;

public enum ManifestVerificationStatus
{
    Pass = 1,
    Mismatch = 2,
    Missing = 3
}

public sealed record ManifestEntry(string FileName, long ExpectedBytes, string ExpectedSha256);

public sealed record ManifestVerificationItem(
    string FileName,
    long ExpectedBytes,
    string ExpectedSha256,
    string? ActualSha256,
    ManifestVerificationStatus Status);

public static class RaintechManifestVerifier
{
    public static IReadOnlyList<ManifestEntry> ParseManifest(string manifestCsv)
    {
        ArgumentNullException.ThrowIfNull(manifestCsv);

        manifestCsv = manifestCsv.TrimStart('\uFEFF');

        var lines = manifestCsv
            .Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (lines.Length == 0)
            throw new FormatException("Manifest CSV is empty.");

        var headers = SplitCsvLine(lines[0]);
        var isVariantA = HasHeaders(headers, "FileName", "Length", "SHA256");
        var isVariantB = HasHeaders(headers, "File", "Bytes", "SHA256");

        if (!isVariantA && !isVariantB)
        {
            throw new FormatException(
                $"Unsupported manifest header format: '{lines[0]}'. Expected (FileName, Length, SHA256) or (File, Bytes, SHA256).");
        }

        var fileIdx = IndexOfHeader(headers, isVariantA ? "FileName" : "File");
        var bytesIdx = IndexOfHeader(headers, isVariantA ? "Length" : "Bytes");
        var hashIdx = IndexOfHeader(headers, "SHA256");

        var entries = new List<ManifestEntry>();
        for (var i = 1; i < lines.Length; i++)
        {
            var cols = SplitCsvLine(lines[i]);
            if (cols.Length <= Math.Max(fileIdx, Math.Max(bytesIdx, hashIdx)))
                throw new FormatException($"Manifest row {i + 1} has fewer columns than expected.");

            var fileName = cols[fileIdx].Trim();
            if (!long.TryParse(cols[bytesIdx].Trim(), out var expectedBytes) || expectedBytes < 0)
                throw new FormatException($"Manifest row {i + 1} has invalid byte length '{cols[bytesIdx]}'.");

            var expectedSha256 = cols[hashIdx].Trim().ToUpperInvariant();
            entries.Add(new ManifestEntry(fileName, expectedBytes, expectedSha256));
        }

        return entries;
    }

    public static IReadOnlyList<ManifestVerificationItem> VerifyDirectory(string directoryPath, string manifestCsv)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
            throw new ArgumentException("Directory path is required.", nameof(directoryPath));

        var entries = ParseManifest(manifestCsv);
        var results = new List<ManifestVerificationItem>(entries.Count);

        foreach (var entry in entries)
        {
            var fullPath = Path.Combine(directoryPath, entry.FileName);
            if (!File.Exists(fullPath))
            {
                results.Add(new ManifestVerificationItem(
                    entry.FileName,
                    entry.ExpectedBytes,
                    entry.ExpectedSha256,
                    ActualSha256: null,
                    Status: ManifestVerificationStatus.Missing));
                continue;
            }

            using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var actualHash = ComputeSha256Hex(stream);
            var status = string.Equals(actualHash, entry.ExpectedSha256, StringComparison.OrdinalIgnoreCase)
                ? ManifestVerificationStatus.Pass
                : ManifestVerificationStatus.Mismatch;

            results.Add(new ManifestVerificationItem(
                entry.FileName,
                entry.ExpectedBytes,
                entry.ExpectedSha256,
                ActualSha256: actualHash,
                Status: status));
        }

        return results;
    }

    public static ManifestVerificationItem VerifyStream(ManifestEntry entry, Stream content)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(content);

        var actualHash = ComputeSha256Hex(content);
        var status = string.Equals(actualHash, entry.ExpectedSha256, StringComparison.OrdinalIgnoreCase)
            ? ManifestVerificationStatus.Pass
            : ManifestVerificationStatus.Mismatch;

        return new ManifestVerificationItem(
            entry.FileName,
            entry.ExpectedBytes,
            entry.ExpectedSha256,
            ActualSha256: actualHash,
            Status: status);
    }

    public static string ComputeSha256Hex(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var bytes = SHA256.HashData(stream);
        return Convert.ToHexString(bytes);
    }

    private static bool HasHeaders(string[] headers, string h1, string h2, string h3) =>
        IndexOfHeader(headers, h1) >= 0 &&
        IndexOfHeader(headers, h2) >= 0 &&
        IndexOfHeader(headers, h3) >= 0;

    private static int IndexOfHeader(string[] headers, string name)
    {
        for (var i = 0; i < headers.Length; i++)
        {
            if (string.Equals(headers[i].Trim(), name, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    private static string[] SplitCsvLine(string line) =>
        line.Split(',').Select(c => c.Trim().Trim('"')).ToArray();
}

public static class RaintechHeaderNormalizer
{
    public static IReadOnlyDictionary<string, string> NormalizeHeaders(string fileName, IReadOnlyList<string> rawHeaders)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("FileName is required.", nameof(fileName));
        ArgumentNullException.ThrowIfNull(rawHeaders);

        var normalized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var key = Path.GetFileName(fileName.Trim()).ToLowerInvariant();

        foreach (var raw in rawHeaders)
        {
            var trimmed = raw.Trim();
            var canonical = key switch
            {
                "purchases.csv" => MapPurchasesHeader(trimmed),
                "purchase_details.csv" => MapPurchaseDetailsHeader(trimmed),
                "sales_details.csv" => MapSalesDetailsHeader(trimmed),
                _ => trimmed
            };

            normalized[trimmed] = canonical;
        }

        return normalized;
    }

    public static string DetectVariant(string fileName, IReadOnlyList<string> rawHeaders)
    {
        var key = Path.GetFileName(fileName.Trim()).ToLowerInvariant();
        var set = new HashSet<string>(rawHeaders.Select(h => h.Trim()), StringComparer.OrdinalIgnoreCase);

        return key switch
        {
            "purchases.csv" when rawHeaders.Count <= 5 => "Purchases-5Col-Trimmed",
            "purchases.csv" when set.Contains("PurchaseDate") => "Purchases-23Col-PurchaseDate",
            "purchases.csv" => "Purchases-23Col-Date",
            "purchase_details.csv" when set.Contains("PInv") && !set.Contains("InvoiceNo") && !set.Contains("ProductName")
                => "PurchaseDetails-FY2022-23",
            "purchase_details.csv" => "PurchaseDetails-FY2023-24+",
            "sales_details.csv" when set.Contains("OSRate") || set.Contains("SInv") || set.Contains("AltQty") || set.Contains("AltUnit")
                => "SalesDetails-FY2025-26+",
            "sales_details.csv" when set.Contains("Margin") => "SalesDetails-FY2024-25",
            _ => "Unknown"
        };
    }

    private static string MapPurchasesHeader(string header) => header.ToLowerInvariant() switch
    {
        "date" or "purchasedate" => "PurchaseDate",
        "invoiceno" or "invno" => "InvoiceNumber",
        "partyname" or "suppliername" => "SupplierName",
        _ => header
    };

    private static string MapPurchaseDetailsHeader(string header) => header.ToLowerInvariant() switch
    {
        "pinv" or "invoiceno" => "InvoiceNumber",
        "date" or "purchasedate" => "PurchaseDate",
        "prodname" or "productname" => "ProductName",
        _ => header
    };

    private static string MapSalesDetailsHeader(string header) => header.ToLowerInvariant() switch
    {
        "sinv" or "invoiceno" => "InvoiceNumber",
        "osrate" => "OpeningStockRate",
        "altqty" => "AlternateQuantity",
        "altunit" => "AlternateUnit",
        "margin" => "Margin",
        _ => header
    };
}
