namespace Chandanala.ERP.Web.Tests.DocIntel;

public sealed class PurchaseOcrReviewGuardrailTests
{
    [Fact]
    public void PurchaseOcrReviewRazor_HasAuthorize_NoDbContext_NoSaveChanges_NoUtf8Bom()
    {
        var path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "src", "Chandanala.ERP.Web", "Components", "Pages", "DocIntel", "PurchaseOcrReview.razor"));

        Assert.True(File.Exists(path), $"Expected PurchaseOcrReview.razor at {path}");

        var bytes = File.ReadAllBytes(path);
        var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        Assert.False(hasBom, "PurchaseOcrReview.razor must be saved as UTF-8 without BOM.");

        var text = File.ReadAllText(path);
        Assert.Contains("@page \"/procurement/ocr-review\"", text);
        Assert.Contains("@attribute [Authorize]", text);
        Assert.DoesNotContain("DbContext", text);
        Assert.DoesNotContain("SaveChanges", text);
        Assert.Contains("new-supplier-card", text);
        Assert.Contains("GstinValidator.Validate", text);
        Assert.Contains("ICreateAndLinkSupplierService", text);
    }
}
