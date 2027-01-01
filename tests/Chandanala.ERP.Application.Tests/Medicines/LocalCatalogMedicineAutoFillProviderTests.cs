using Chandanala.ERP.Application.Medicines.Services;

namespace Chandanala.ERP.Application.Tests.Medicines;

public sealed class LocalCatalogMedicineAutoFillProviderTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("d")]
    public void RankAndSelect_EmptyOrShortQuery_ReturnsEmpty(string query)
    {
        var items = new[]
        {
            new MedicineAutoFillResult("LocalCatalog", "MED-1", "Dolo 650", "30049099", "Micro Labs", 12m, "15 Tabs")
        };

        var result = LocalCatalogMedicineAutoFillProvider.RankAndSelect(items, query);

        Assert.Empty(result);
    }

    [Fact]
    public void RankAndSelect_RanksPrefixBeforeContains_Deduplicates_AndCapsAtEight()
    {
        var items = new List<MedicineAutoFillResult>
        {
            new("LocalCatalog", "MED-1", "Ultra Para 500", "3004", "Acme", 12m, "10 Tab"),
            new("LocalCatalog", "MED-2", "Paracip 500", "3004", "Cipla", 12m, "10 Tab"),
            new("RaintechDraft", "RT-2", "paracip 500", "3004", "Cipla", 12m, "10 Tab"),
            new("LocalCatalog", "MED-3", "Para Aid", "3004", "Sun", 12m, "10 Tab"),
            new("LocalCatalog", "MED-4", "Paracet 650", "3004", "Lab A", 12m, "10 Tab"),
            new("LocalCatalog", "MED-5", "Paraclear", "3004", "Lab B", 12m, "10 Tab"),
            new("LocalCatalog", "MED-6", "Parafast", "3004", "Lab C", 12m, "10 Tab"),
            new("LocalCatalog", "MED-7", "Paragesic", "3004", "Lab D", 12m, "10 Tab"),
            new("LocalCatalog", "MED-8", "Paramed", "3004", "Lab E", 12m, "10 Tab"),
            new("LocalCatalog", "MED-9", "Paraplus", "3004", "Lab F", 12m, "10 Tab"),
            new("LocalCatalog", "MED-10", "Parazet", "3004", "Lab G", 12m, "10 Tab")
        };

        var results = LocalCatalogMedicineAutoFillProvider.RankAndSelect(items, "para", maxResults: 20);

        Assert.Equal(LocalCatalogMedicineAutoFillProvider.DefaultMaxResults, results.Count);
        Assert.All(results, r => Assert.StartsWith("Para", r.ProductName, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(1, results.Count(r => r.ProductName.Equals("Paracip 500", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Apply_SuggestionWithNullOptionalFields_PreservesExistingUserValues()
    {
        var existingMfgId = Guid.NewGuid();
        var existingPackId = Guid.NewGuid();

        var target = new MedicineAutoFillDraftTarget
        {
            BrandName = "Dol",
            HsnCode = "30049099",
            GstPercent = 12m,
            ManufacturerId = existingMfgId,
            PackSizeId = existingPackId
        };

        var suggestion = new MedicineAutoFillResult(
            ProviderName: "RaintechDraft",
            ExternalProductId: "RT-99",
            ProductName: "Dolo 650",
            HsnCode: null,
            ManufacturerName: null,
            GstPercent: null,
            PackSize: null);

        var outcome = MedicineAutoFillDraftApplier.Apply(
            target,
            suggestion,
            [(existingMfgId, "Micro Labs")],
            [(existingPackId, "1*15")]);

        Assert.Equal("Dolo 650", target.BrandName);
        Assert.Equal("30049099", target.HsnCode);
        Assert.Equal(12m, target.GstPercent);
        Assert.Equal(existingMfgId, target.ManufacturerId);
        Assert.Equal(existingPackId, target.PackSizeId);
        Assert.Equal(string.Empty, target.QuickManufacturerName);
        Assert.False(outcome.ManufacturerMatched);
        Assert.False(outcome.ManufacturerPrefilledForQuickAdd);
        Assert.False(outcome.PackSizeMatched);
    }

    [Fact]
    public void Apply_WhenManufacturerMissing_PrefillsQuickAddWithoutMutatingManufacturerId()
    {
        var target = new MedicineAutoFillDraftTarget
        {
            BrandName = "Mon",
            ManufacturerId = Guid.Empty
        };

        var suggestion = new MedicineAutoFillResult(
            ProviderName: "RaintechDraft",
            ExternalProductId: "RT-10",
            ProductName: "Montair LC",
            HsnCode: "300490",
            ManufacturerName: "Cipla Health",
            GstPercent: 12m,
            PackSize: "1*10");

        var packId = Guid.NewGuid();
        var outcome = MedicineAutoFillDraftApplier.Apply(
            target,
            suggestion,
            [(Guid.NewGuid(), "Micro Labs")],
            [(packId, "1*10")]);

        Assert.Equal("Montair LC", target.BrandName);
        Assert.Equal("300490", target.HsnCode);
        Assert.Equal(12m, target.GstPercent);
        Assert.Equal(Guid.Empty, target.ManufacturerId);
        Assert.Equal("Cipla Health", target.QuickManufacturerName);
        Assert.Equal(packId, target.PackSizeId);
        Assert.False(outcome.ManufacturerMatched);
        Assert.True(outcome.ManufacturerPrefilledForQuickAdd);
        Assert.True(outcome.PackSizeMatched);
    }

    [Fact]
    public void Apply_WhenManufacturerExistsCaseInsensitive_SelectsExistingId()
    {
        var ciplaId = Guid.NewGuid();
        var target = new MedicineAutoFillDraftTarget
        {
            QuickManufacturerName = "old text"
        };

        var suggestion = new MedicineAutoFillResult(
            ProviderName: "LocalCatalog",
            ExternalProductId: "MED-5",
            ProductName: "Asthalin",
            HsnCode: null,
            ManufacturerName: "cipla ltd",
            GstPercent: null,
            PackSize: null);

        var outcome = MedicineAutoFillDraftApplier.Apply(
            target,
            suggestion,
            [(ciplaId, "Cipla Ltd")],
            []);

        Assert.Equal(ciplaId, target.ManufacturerId);
        Assert.Equal(string.Empty, target.QuickManufacturerName);
        Assert.True(outcome.ManufacturerMatched);
        Assert.False(outcome.ManufacturerPrefilledForQuickAdd);
    }

    [Theory]
    [InlineData(null, "  Dolo 650  ", "Dolo 650")]
    [InlineData("", "Montair LC", "Montair LC")]
    [InlineData("   ", "Pan D", "Pan D")]
    [InlineData(null, null, "")]
    [InlineData("  Paracetamol  ", "Dolo 650", "Paracetamol")]
    public void ResolveGenericName_FallsBackToBrandNameWhenBlankAndPreservesExisting(
        string? existingGeneric,
        string? brandName,
        string expected)
    {
        var resolved = MedicineAutoFillDraftApplier.ResolveGenericName(existingGeneric, brandName);
        Assert.Equal(expected, resolved);
    }

    [Fact]
    public void Apply_LocalCatalogSuggestionWithNullMetadata_SetsBrandNameWithoutThrowing()
    {
        var target = new MedicineAutoFillDraftTarget
        {
            BrandName = "DOLO",
            ManufacturerId = Guid.Empty,
            QuickManufacturerName = string.Empty
        };

        var suggestion = new MedicineAutoFillResult(
            ProviderName: "LocalCatalog",
            ExternalProductId: "RT-5598",
            ProductName: "DOLO-650 TAB 1*15",
            HsnCode: null,
            ManufacturerName: null,
            GstPercent: null,
            PackSize: null);

        var outcome = MedicineAutoFillDraftApplier.Apply(target, suggestion, [], []);

        Assert.Equal("DOLO-650 TAB 1*15", target.BrandName);
        Assert.Equal(Guid.Empty, target.ManufacturerId);
        Assert.Equal(string.Empty, target.QuickManufacturerName);
        Assert.False(outcome.ManufacturerMatched);
        Assert.False(outcome.ManufacturerPrefilledForQuickAdd);
        Assert.False(outcome.PackSizeMatched);
    }
}
