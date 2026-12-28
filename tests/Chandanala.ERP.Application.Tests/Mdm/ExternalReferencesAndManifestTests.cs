using System.Text;
using Chandanala.ERP.Application.Mdm;
using Chandanala.ERP.Domain.Mdm;

namespace Chandanala.ERP.Application.Tests.Mdm;

public sealed class ExternalReferencesAndManifestTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
    private static readonly string ValidHash = new('A', 64);

    [Fact]
    public void ExternalEntityReference_Create_ValidatesGuardsAndNormalizesFields()
    {
        var canonicalId = Guid.NewGuid();
        var refEntity = ExternalEntityReference.Create(
            sourceSystem: "raintech",
            entityType: ExternalEntityType.Product,
            externalId: " P-1001 ",
            canonicalEntityId: canonicalId,
            sourceFiscalYear: "fy2024-25",
            sourceSha256: ValidHash.ToLowerInvariant(),
            status: ExternalReferenceStatus.Verified,
            createdAtUtc: FixedNow);

        Assert.Equal("RAINTECH", refEntity.SourceSystem);
        Assert.Equal("P-1001", refEntity.ExternalId);
        Assert.Equal("FY2024-25", refEntity.SourceFiscalYear);
        Assert.Equal(ValidHash, refEntity.SourceSha256);

        Assert.Throws<ArgumentException>(() => ExternalEntityReference.Create(
            "", ExternalEntityType.Product, "P-1", canonicalId, "FY2024-25", ValidHash, ExternalReferenceStatus.Verified, FixedNow));
        Assert.Throws<ArgumentException>(() => ExternalEntityReference.Create(
            "RAINTECH", ExternalEntityType.Product, " ", canonicalId, "FY2024-25", ValidHash, ExternalReferenceStatus.Verified, FixedNow));
        Assert.Throws<ArgumentException>(() => ExternalEntityReference.Create(
            "RAINTECH", ExternalEntityType.Product, "P-1", Guid.Empty, "FY2024-25", ValidHash, ExternalReferenceStatus.Verified, FixedNow));
        Assert.Throws<ArgumentException>(() => ExternalEntityReference.Create(
            "RAINTECH", ExternalEntityType.Product, "P-1", canonicalId, "", ValidHash, ExternalReferenceStatus.Verified, FixedNow));
        Assert.Throws<ArgumentException>(() => ExternalEntityReference.Create(
            "RAINTECH", ExternalEntityType.Product, "P-1", canonicalId, "FY2024-25", "SHORT", ExternalReferenceStatus.Verified, FixedNow));
        Assert.Throws<ArgumentException>(() => ExternalEntityReference.Create(
            "RAINTECH", ExternalEntityType.Product, "P-1", canonicalId, "FY2024-25", new string('Z', 64), ExternalReferenceStatus.Verified, FixedNow));
        Assert.Throws<ArgumentException>(() => ExternalEntityReference.Create(
            "RAINTECH", ExternalEntityType.Product, "P-1", canonicalId, "FY2024-25", ValidHash, ExternalReferenceStatus.Verified, FixedNow, id: Guid.Empty));
    }

    [Fact]
    public void RaintechManifestVerifier_SupportsVariantAAndVariantB_PassMismatchAndMissing()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"raintech-manifest-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var goodFile = Path.Combine(tempDir, "Purchases.csv");
            var goodContent = Encoding.UTF8.GetBytes("Date,InvoiceNo\n2024-04-01,INV-1\n");
            File.WriteAllBytes(goodFile, goodContent);
            using var goodStream = new MemoryStream(goodContent);
            var goodHash = RaintechManifestVerifier.ComputeSha256Hex(goodStream);

            var badFile = Path.Combine(tempDir, "Sales.csv");
            File.WriteAllText(badFile, "tampered", Encoding.UTF8);

            // Variant A (FY2022-23, FY2023-24)
            var variantA = $"""
                FileName,Length,SHA256
                Purchases.csv,{goodContent.Length},{goodHash}
                Sales.csv,8,{new string('0', 64)}
                Missing.csv,12,{new string('1', 64)}
                """;
            var resultsA = RaintechManifestVerifier.VerifyDirectory(tempDir, variantA);
            Assert.Equal(ManifestVerificationStatus.Pass, resultsA[0].Status);
            Assert.Equal(ManifestVerificationStatus.Mismatch, resultsA[1].Status);
            Assert.Equal(ManifestVerificationStatus.Missing, resultsA[2].Status);

            // Variant B (FY2024-25..FY2026-27)
            var variantB = $"""
                File,Bytes,SHA256
                Purchases.csv,{goodContent.Length},{goodHash}
                """;
            var resultsB = RaintechManifestVerifier.VerifyDirectory(tempDir, variantB);
            Assert.Single(resultsB);
            Assert.Equal(ManifestVerificationStatus.Pass, resultsB[0].Status);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void RaintechHeaderNormalizer_NormalizesFiscalYearVariantsCleanly()
    {
        var purchases23 = new[] { "Date", "InvoiceNo", "SupplierName" };
        Assert.Equal("PurchaseDate", RaintechHeaderNormalizer.NormalizeHeaders("Purchases.csv", purchases23)["Date"]);
        Assert.Equal("Purchases-5Col-Trimmed", RaintechHeaderNormalizer.DetectVariant("Purchases.csv", purchases23));

        var purchasesDate = Enumerable.Range(1, 22).Select(i => $"Col{i}").Append("PurchaseDate").ToArray();
        Assert.Equal("Purchases-23Col-PurchaseDate", RaintechHeaderNormalizer.DetectVariant("Purchases.csv", purchasesDate));

        var pdFy22 = new[] { "PInv", "Qty", "Rate" };
        Assert.Equal("InvoiceNumber", RaintechHeaderNormalizer.NormalizeHeaders("Purchase_Details.csv", pdFy22)["PInv"]);
        Assert.Equal("PurchaseDetails-FY2022-23", RaintechHeaderNormalizer.DetectVariant("Purchase_Details.csv", pdFy22));

        var pdFy24 = new[] { "InvoiceNo", "PurchaseDate", "ProductName", "Qty" };
        Assert.Equal("PurchaseDetails-FY2023-24+", RaintechHeaderNormalizer.DetectVariant("Purchase_Details.csv", pdFy24));

        var sdFy24 = new[] { "InvoiceNo", "ProductName", "Margin" };
        Assert.Equal("SalesDetails-FY2024-25", RaintechHeaderNormalizer.DetectVariant("Sales_Details.csv", sdFy24));

        var sdFy25 = new[] { "SInv", "OSRate", "AltQty", "AltUnit" };
        var map25 = RaintechHeaderNormalizer.NormalizeHeaders("Sales_Details.csv", sdFy25);
        Assert.Equal("InvoiceNumber", map25["SInv"]);
        Assert.Equal("OpeningStockRate", map25["OSRate"]);
        Assert.Equal("AlternateQuantity", map25["AltQty"]);
        Assert.Equal("AlternateUnit", map25["AltUnit"]);
        Assert.Equal("SalesDetails-FY2025-26+", RaintechHeaderNormalizer.DetectVariant("Sales_Details.csv", sdFy25));
    }
}
