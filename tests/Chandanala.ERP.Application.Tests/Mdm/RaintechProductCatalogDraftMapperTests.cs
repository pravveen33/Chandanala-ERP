using System.Text;
using Chandanala.ERP.Application.Mdm;

namespace Chandanala.ERP.Application.Tests.Mdm;

public sealed class RaintechProductCatalogDraftMapperTests
{
    [Fact]
    public void MapFromCsv_QuotedProductAndCompanyWithCommasAndEscapedQuotes_ParsesVerbatim()
    {
        const string csv =
            "\"ProductID\",\"ProductName\",\"Company\",\"HSN\",\"GSTPercent\",\"PackSize\"\n" +
            "\"PRD-101\",\"Paracetamol 650, \"\"Extra\"\" Fast\",\"Cipla Health, Ltd.\",\"30049099\",\"12\",\"10x15 Tab\"\n";

        var drafts = RaintechProductCatalogDraftMapper.MapFromCsv(csv, "FY2025-26", "Purchase_Details.csv");

        var draft = Assert.Single(drafts);
        Assert.Equal("PRD-101", draft.ExternalProductId);
        Assert.Equal("Paracetamol 650, \"Extra\" Fast", draft.ProductName);
        Assert.Equal("Cipla Health, Ltd.", draft.ManufacturerName);
        Assert.Equal("30049099", draft.HsnCode);
        Assert.Equal(12m, draft.GstPercent);
        Assert.Equal("10x15 Tab", draft.PackSize);
        Assert.Equal("FY2025-26", draft.SourceFiscalYear);
        Assert.Equal("Purchase_Details.csv", draft.SourceFile);
    }

    [Fact]
    public void MapFromCsv_AliasHeaders_NormalizesProdNameHsnMfgGstPercentAndPacking()
    {
        const string csv =
            "ProductId,ProdName,HSNCode,Mfg,GST%,Packing\n" +
            "204,Dolo 650,3004,Micro Labs,12%,15 Tabs\n";

        var drafts = RaintechProductCatalogDraftMapper.MapFromCsv(csv, "FY2024-25", "Purchase_Details.csv");

        var draft = Assert.Single(drafts);
        Assert.Equal("204", draft.ExternalProductId);
        Assert.Equal("Dolo 650", draft.ProductName);
        Assert.Equal("3004", draft.HsnCode);
        Assert.Equal("Micro Labs", draft.ManufacturerName);
        Assert.Equal(12m, draft.GstPercent);
        Assert.Equal("15 Tabs", draft.PackSize);
    }

    [Fact]
    public void Deduplicate_PrefersLatestFiscalYearAndRichestFieldsOnTie()
    {
        var drafts = new[]
        {
            new RaintechProductCatalogDraft("P-1", "Azithral 500", "30042099", "Alembic", 12m, "5 Tab", "FY2023-24", "Purchase_Details.csv"),
            new RaintechProductCatalogDraft("P-2", "  azithral   500 ", null, "Alembic", null, null, "FY2025-26", "Purchase_Details.csv"),
            new RaintechProductCatalogDraft("P-3", "AZITHRAL 500", "30042099", "Alembic Pharma", 12m, "5 Tab", "FY2025-26", "Item_Master.csv")
        };

        var result = RaintechProductCatalogDraftMapper.Deduplicate(drafts);

        var winner = Assert.Single(result);
        Assert.Equal("P-3", winner.ExternalProductId);
        Assert.Equal("FY2025-26", winner.SourceFiscalYear);
        Assert.Equal("Alembic Pharma", winner.ManufacturerName);
        Assert.Equal("30042099", winner.HsnCode);
        Assert.Equal(12m, winner.GstPercent);
        Assert.Equal("5 Tab", winner.PackSize);
    }

    [Fact]
    public void MapFromCsv_MissingOptionalFieldsAndTaxAmountsOnly_LeavesOptionalFieldsNull()
    {
        const string csv =
            "ProductID,ProductName,CGSTAmt,SGSTAmt,IGSTAmt,GrandTotal\n" +
            "301,Pan 40,6.00,6.00,0.00,112.00\n" +
            "302,   ,0.00,0.00,0.00,0.00\n";

        var drafts = RaintechProductCatalogDraftMapper.MapFromCsv(csv, "FY2022-23", "Purchase_Details.csv");

        var draft = Assert.Single(drafts);
        Assert.Equal("301", draft.ExternalProductId);
        Assert.Equal("Pan 40", draft.ProductName);
        Assert.Null(draft.HsnCode);
        Assert.Null(draft.ManufacturerName);
        Assert.Null(draft.GstPercent);
        Assert.Null(draft.PackSize);
    }

    [Fact]
    public async Task MapFromFiscalYearDirectories_WithOptionalItemMasterAndProvider_DeduplicatesAndSearchesReadOnly()
    {
        var root = Path.Combine(Path.GetTempPath(), $"raintech-autofill-{Guid.NewGuid():N}");
        var fy24 = Path.Combine(root, "FY2024-25");
        var fy25 = Path.Combine(root, "FY2025-26");
        Directory.CreateDirectory(fy24);
        Directory.CreateDirectory(fy25);

        try
        {
            File.WriteAllText(
                Path.Combine(fy24, "Purchase_Details.csv"),
                "ProductID,ProdName,Qty\n10,Montair LC,5\n",
                new UTF8Encoding(false));

            File.WriteAllText(
                Path.Combine(fy25, "Item_Master.csv"),
                "ProductID,ProductName,Manufacturer,HSN,GST%,Pack\n10,Montair LC,Cipla,3004,12%,10 Tab\n11,Dolo 650,Micro Labs,30049099,12%,15 Tab\n",
                new UTF8Encoding(false));

            var drafts = RaintechProductCatalogDraftMapper.MapFromFiscalYearDirectories(
                [(fy24, "FY2024-25"), (fy25, "FY2025-26")],
                optionalItemMasterFileName: "Item_Master.csv");

            Assert.Equal(2, drafts.Count);

            var provider = new RaintechDraftAutoFillProvider(drafts);
            var matches = await provider.SearchAsync("Cipla", maxResults: 5);

            var match = Assert.Single(matches);
            Assert.Equal(RaintechDraftAutoFillProvider.DefaultProviderName, match.ProviderName);
            Assert.Equal("Montair LC", match.ProductName);
            Assert.Equal("Cipla", match.ManufacturerName);
            Assert.Equal(12m, match.GstPercent);
            Assert.Equal("FY2025-26", match.SourceFiscalYear);
            Assert.Equal("Item_Master.csv", match.SourceFile);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
