using Chandanala.ERP.Domain.Core;

namespace Chandanala.ERP.Domain.Tests;

public sealed class PrintConfigurationTests
{
    [Fact]
    public void CreateDefault_RetailAndWholesale_HaveExpectedDefaults()
    {
        var retail = PrintConfiguration.CreateDefault(PrintProfileType.Retail);
        Assert.Equal(PaperSizeOption.Thermal80mm, retail.PaperSize);
        Assert.Equal(PaperOrientation.Portrait, retail.Orientation);
        Assert.True(retail.AutoPrint);
        Assert.False(retail.PreviewBeforePrint);
        Assert.True(retail.ShowLogo);
        Assert.True(retail.ShowAiPharmacistIcon);
        Assert.Equal("DUPLICATE", retail.DuplicateWatermarkText);

        var wholesale = PrintConfiguration.CreateDefault(PrintProfileType.Wholesale);
        Assert.Equal(PaperSizeOption.A4, wholesale.PaperSize);
        Assert.Equal(PaperOrientation.Portrait, wholesale.Orientation);
        Assert.False(wholesale.AutoPrint);
        Assert.True(wholesale.PreviewBeforePrint);
        Assert.True(wholesale.ShowLogo);
        Assert.True(wholesale.ShowGstDetails);
        Assert.Equal("DUPLICATE", wholesale.DuplicateWatermarkText);

        var barcode = PrintConfiguration.CreateDefault(PrintProfileType.Barcode);
        Assert.False(barcode.AutoPrint);
        Assert.True(barcode.PreviewBeforePrint);
        Assert.True(barcode.ShowBarcodeQr);
    }

    [Fact]
    public void Update_InvalidCopiesOrNegativeMargins_Throws()
    {
        var config = PrintConfiguration.CreateDefault(PrintProfileType.Retail);

        Assert.Throws<ArgumentOutOfRangeException>(() => config.Update(
            PaperSizeOption.Thermal80mm, PaperOrientation.Portrait, 0,
            2m, 2m, 2m, 2m, PrintFontScale.Normal,
            true, true, true, false, false, true, "DUPLICATE", null, null, null, null));

        Assert.Throws<ArgumentOutOfRangeException>(() => config.Update(
            PaperSizeOption.Thermal80mm, PaperOrientation.Portrait, 1,
            -1m, 2m, 2m, 2m, PrintFontScale.Normal,
            true, true, true, false, false, true, "DUPLICATE", null, null, null, null));

        Assert.Throws<ArgumentOutOfRangeException>(() => config.Update(
            PaperSizeOption.Thermal80mm, PaperOrientation.Portrait, 1,
            2m, 2m, 2m, -0.5m, PrintFontScale.Normal,
            true, true, true, false, false, true, "DUPLICATE", null, null, null, null));
    }

    [Fact]
    public void Update_BlankDuplicateWatermark_DefaultsToDuplicate()
    {
        var config = PrintConfiguration.CreateDefault(PrintProfileType.Wholesale);
        config.Update(
            PaperSizeOption.A4, PaperOrientation.Landscape, 2,
            5m, 5m, 5m, 5m, PrintFontScale.Large,
            true, false, true, true, true, false, "   ", "Header", "Footer", "Terms", null);

        Assert.Equal("DUPLICATE", config.DuplicateWatermarkText);
        Assert.Equal(2, config.Copies);
        Assert.Equal(PaperOrientation.Landscape, config.Orientation);
    }

    [Fact]
    public void PrinterProfile_RequiresNameAndTracksTestStatus()
    {
        Assert.Throws<ArgumentException>(() => PrinterProfile.Create(
            "   ", PrinterCategory.Thermal, "Retail Counter 1",
            PrinterConnectionType.Browser, PaperSizeOption.Thermal80mm));

        var printer = PrinterProfile.Create(
            "Counter-1 Thermal", PrinterCategory.Thermal, "Retail Counter 1",
            PrinterConnectionType.Browser, PaperSizeOption.Thermal80mm, isDefault: true);

        printer.RecordTestStatus("Browser preview OK");
        Assert.Equal("Browser preview OK", printer.LastTestStatus);
        Assert.True(printer.IsDefault);
        Assert.True(printer.IsEnabled);

        printer.SetEnabled(false);
        Assert.False(printer.IsEnabled);
    }
}
