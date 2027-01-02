namespace Chandanala.ERP.Web.Tests.Settings;

public sealed class StoreSettingsRazorGuardrailTests
{
    [Fact]
    public void StoreSettingsRazor_HasNoDbContextNoSaveChanges_AndNoUtf8Bom()
    {
        var path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "src", "Chandanala.ERP.Web", "Components", "Pages", "Settings", "StoreSettings.razor"));

        Assert.True(File.Exists(path), $"Expected StoreSettings.razor at {path}");

        var bytes = File.ReadAllBytes(path);
        var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        Assert.False(hasBom, "StoreSettings.razor must be saved as UTF-8 without BOM.");

        var text = File.ReadAllText(path);
        Assert.DoesNotContain("@inject CoreDbContext", text);
        Assert.DoesNotContain("@inject OperationsDbContext", text);
        Assert.DoesNotContain("SaveChangesAsync", text);
        Assert.Contains("@attribute [Authorize]", text);
        Assert.Contains("IStoreSettingsService", text);
    }
}
