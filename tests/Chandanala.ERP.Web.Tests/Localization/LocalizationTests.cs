using System.Xml.Linq;
using Chandanala.ERP.Web.Localization;

namespace Chandanala.ERP.Web.Tests.Localization;

public sealed class LocalizationTests
{
    private static readonly string[] CoreNavKeys =
    [
        "AppTitle",
        "PharmacyName",
        "Nav_Dashboard",
        "Nav_Sales",
        "Nav_Purchases",
        "Nav_Inventory",
        "Nav_Medicines",
        "Nav_Finance",
        "Nav_DocIntel",
        "Nav_ProposalReview",
        "Nav_Settings",
        "Nav_FeatureModules",
        "Nav_MainNavigation",
        "Nav_ToggleMenu",
        "Lang_Label"
    ];

    private static readonly string[] SalesKeys =
    [
        "Sales_Title",
        "Sales_AddItem",
        "Sales_Medicine",
        "Sales_SelectMedicine",
        "Sales_Batch",
        "Sales_BatchFefoLabel",
        "Sales_SelectBatch",
        "Sales_NoAvailableBatches",
        "Sales_UnitMode",
        "Sales_PackStrip",
        "Sales_LooseUnit",
        "Sales_Qty",
        "Sales_QtyShort",
        "Sales_RateInclusive",
        "Sales_RatePreTax",
        "Sales_RateHint",
        "Sales_Price",
        "Sales_Gst",
        "Sales_GstPercent",
        "Sales_Discount",
        "Sales_DiscountShort",
        "Sales_GstInclusive",
        "Sales_AddToCart",
        "Sales_Cart",
        "Sales_EmptyCart",
        "Sales_Net",
        "Sales_SubtotalTaxable",
        "Sales_Total",
        "Sales_GrandTotal",
        "Sales_Customer",
        "Sales_CustomerNameRequired",
        "Sales_Mobile",
        "Sales_PaymentMode",
        "Sales_PaymentCash",
        "Sales_PaymentCard",
        "Sales_PaymentUpi",
        "Sales_PaymentCredit",
        "Sales_PrescriptionRef",
        "Sales_PrescriptionRefPlaceholder",
        "Sales_DoctorName",
        "Sales_DoctorNamePlaceholder",
        "Sales_DispensingRole",
        "Sales_ActiveStoreLicence",
        "Sales_PharmacistApproved",
        "Sales_DuplicateCopyRetained",
        "Sales_DuplicateCopyRef",
        "Sales_DuplicateCopyRefPlaceholder",
        "Sales_SaveBill",
        "Sales_Processing",
        "Sales_RemoveItem",
        "Sales_RecentInvoices",
        "Sales_NoInvoices",
        "Sales_InvoiceNumber",
        "Sales_Date",
        "Sales_Amount",
        "Sales_Status",
        "Sales_StatusCancelled",
        "Sales_StatusCompleted",
        "Sales_Receipt",
        "Sales_Cancel",
        "Sales_InvoicePreview",
        "Sales_Expiry",
        "Sales_PrintInvoice",
        "Sales_Close",
        "Sales_StatutoryWarning"
    ];

    [Theory]
    [InlineData("en-IN", "en-IN")]
    [InlineData("te-IN", "te-IN")]
    [InlineData("hi-IN", "hi-IN")]
    [InlineData("EN-in", "en-IN")]
    [InlineData("fr-FR", "en-IN")]
    [InlineData("", "en-IN")]
    [InlineData(null, "en-IN")]
    public void ResolveSupportedCulture_ReturnsExpectedCulture(string? input, string expected)
    {
        var result = CulturePolicy.ResolveSupportedCulture(input);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("en-IN", true)]
    [InlineData("te-IN", true)]
    [InlineData("hi-IN", true)]
    [InlineData("fr-FR", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsSupportedCulture_ValidatesAllowlist(string? input, bool expected)
    {
        Assert.Equal(expected, CulturePolicy.IsSupportedCulture(input));
    }

    [Theory]
    [InlineData("/settings/modules", true)]
    [InlineData("/sales", true)]
    [InlineData("/", true)]
    [InlineData("https://evil.example", false)]
    [InlineData("//evil.example", false)]
    [InlineData("/\\evil.example", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsSafeLocalRedirect_RejectsNonLocalUrls(string? redirectUri, bool expected)
    {
        Assert.Equal(expected, CulturePolicy.IsSafeLocalRedirect(redirectUri));
    }

    [Theory]
    [InlineData("SharedResources.en-IN.resx")]
    [InlineData("SharedResources.te-IN.resx")]
    [InlineData("SharedResources.hi-IN.resx")]
    public void ResourceFiles_ContainNonEmptyCoreNavigationKeys(string fileName)
    {
        var path = Path.Combine(FindRepoRoot(), "src", "Chandanala.ERP.Web", "Resources", fileName);
        Assert.True(File.Exists(path), $"Expected resource file not found: {path}");

        var doc = XDocument.Load(path);
        var entries = doc.Root!
            .Elements("data")
            .ToDictionary(
                e => e.Attribute("name")!.Value,
                e => e.Element("value")?.Value ?? string.Empty);

        foreach (var key in CoreNavKeys)
        {
            Assert.True(entries.TryGetValue(key, out var value), $"Missing key '{key}' in {fileName}");
            Assert.False(string.IsNullOrWhiteSpace(value), $"Empty value for key '{key}' in {fileName}");
        }
    }

    [Theory]
    [InlineData("SharedResources.en-IN.resx")]
    [InlineData("SharedResources.te-IN.resx")]
    [InlineData("SharedResources.hi-IN.resx")]
    public void ResourceFiles_ContainNonEmptySalesKeys(string fileName)
    {
        var path = Path.Combine(FindRepoRoot(), "src", "Chandanala.ERP.Web", "Resources", fileName);
        Assert.True(File.Exists(path), $"Expected resource file not found: {path}");

        var doc = XDocument.Load(path);
        var entries = doc.Root!
            .Elements("data")
            .ToDictionary(
                e => e.Attribute("name")!.Value,
                e => e.Element("value")?.Value ?? string.Empty);

        foreach (var key in SalesKeys)
        {
            Assert.True(entries.TryGetValue(key, out var value), $"Missing key '{key}' in {fileName}");
            Assert.False(string.IsNullOrWhiteSpace(value), $"Empty value for key '{key}' in {fileName}");
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "CHANDANALA-CORE.slnx")))
                return dir.FullName;

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate CHANDANALA-CORE.slnx from test base directory.");
    }
}
