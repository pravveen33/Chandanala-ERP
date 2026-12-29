using Chandanala.ERP.Domain.Core;
using Chandanala.ERP.Web.Components.Shared;

namespace Chandanala.ERP.Web.Tests.Shared;

public sealed class PrintableInvoiceModelsTests
{
    [Fact]
    public void BuildPageSizeRule_DefaultsToA5LandscapeWith5mmMargins()
    {
        var rule = PrintableInvoiceHelpers.BuildPageSizeRule(null);
        Assert.Equal("@page { size: A5 landscape; margin: 5mm 5mm 5mm 5mm; }", rule);
    }

    [Fact]
    public void BuildPageSizeRule_RespectsConfiguredPaperOrientationAndMargins()
    {
        var cfg = PrintConfiguration.CreateDefault(PrintProfileType.Retail);
        cfg.Update(
            PaperSizeOption.A4,
            PaperOrientation.Portrait,
            1,
            8m,
            6m,
            8m,
            6m,
            PrintFontScale.Large,
            showLogo: true,
            showAiPharmacistIcon: false,
            showGstDetails: true,
            showBarcodeQr: true,
            previewBeforePrint: true,
            autoPrint: false,
            duplicateWatermarkText: "DUPLICATE",
            headerText: null,
            footerText: null,
            customTerms: null,
            defaultPrinterProfileId: null);

        var rule = PrintableInvoiceHelpers.BuildPageSizeRule(cfg);
        Assert.Equal("@page { size: A4 portrait; margin: 8mm 6mm 8mm 6mm; }", rule);
        Assert.Equal("12px", PrintableInvoiceHelpers.ResolveFontScalePx(cfg.FontScale));
    }

    [Fact]
    public void BuildInlineBarcodeSvg_GeneratesDeterministicSvgAndSkipsBlank()
    {
        Assert.Equal(string.Empty, PrintableInvoiceHelpers.BuildInlineBarcodeSvg("   "));

        var svg1 = PrintableInvoiceHelpers.BuildInlineBarcodeSvg("SINV-0001-2026/27");
        var svg2 = PrintableInvoiceHelpers.BuildInlineBarcodeSvg("SINV-0001-2026/27");

        Assert.Equal(svg1, svg2);
        Assert.StartsWith("<svg ", svg1);
        Assert.EndsWith("</svg>", svg1);
        Assert.Contains("<rect ", svg1);
    }
}
