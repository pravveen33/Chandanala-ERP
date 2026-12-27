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
