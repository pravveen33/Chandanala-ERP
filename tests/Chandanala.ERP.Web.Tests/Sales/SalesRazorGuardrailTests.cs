namespace Chandanala.ERP.Web.Tests.Sales;

public sealed class SalesRazorGuardrailTests
{
    [Fact]
    public void SalesRazor_HasNoConcreteDbContextNoSaveChanges_AndNoUtf8Bom()
    {
        var path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "src", "Chandanala.ERP.Web", "Components", "Pages", "Sales.razor"));

        Assert.True(File.Exists(path), $"Expected Sales.razor at {path}");

        var bytes = File.ReadAllBytes(path);
        var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        Assert.False(hasBom, "Sales.razor must be saved as UTF-8 without BOM.");

        var text = File.ReadAllText(path);
        Assert.DoesNotContain("@inject OperationsDbContext", text);
        Assert.DoesNotContain("@inject CoreDbContext", text);
        Assert.DoesNotContain("CoreDbFactory", text);
        Assert.DoesNotContain("SaveChangesAsync", text);
        Assert.Contains("— ₹{cartNet:N2}", text);
        Assert.Contains("Cancelled Successfully — stock restored.", text);
    }
}
