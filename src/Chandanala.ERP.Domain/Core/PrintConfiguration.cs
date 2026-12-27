using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Core;

public sealed class PrintConfiguration : AuditableEntity
{
    private PrintConfiguration()
    {
    }

    public PrintProfileType ProfileType { get; private set; }

    public PaperSizeOption PaperSize { get; private set; } = PaperSizeOption.A4;

    public PaperOrientation Orientation { get; private set; } = PaperOrientation.Portrait;

    public int Copies { get; private set; } = 1;

    public decimal MarginTopMm { get; private set; } = 5m;

    public decimal MarginRightMm { get; private set; } = 5m;

    public decimal MarginBottomMm { get; private set; } = 5m;

    public decimal MarginLeftMm { get; private set; } = 5m;

    public PrintFontScale FontScale { get; private set; } = PrintFontScale.Normal;

    public bool ShowLogo { get; private set; } = true;

    public bool ShowAiPharmacistIcon { get; private set; }

    public bool ShowGstDetails { get; private set; } = true;

    public bool ShowBarcodeQr { get; private set; }

    public bool PreviewBeforePrint { get; private set; } = true;

    public bool AutoPrint { get; private set; }

    public string DuplicateWatermarkText { get; private set; } = "DUPLICATE";

    public string? HeaderText { get; private set; }

    public string? FooterText { get; private set; }

    public string? CustomTerms { get; private set; }

    public Guid? DefaultPrinterProfileId { get; private set; }

    public static PrintConfiguration CreateDefault(PrintProfileType profileType) => profileType switch
    {
        PrintProfileType.Retail => new PrintConfiguration
        {
            ProfileType = PrintProfileType.Retail,
            PaperSize = PaperSizeOption.Thermal80mm,
            Orientation = PaperOrientation.Portrait,
            Copies = 1,
            MarginTopMm = 2m,
            MarginRightMm = 2m,
            MarginBottomMm = 2m,
            MarginLeftMm = 2m,
            FontScale = PrintFontScale.Normal,
            ShowLogo = true,
            ShowAiPharmacistIcon = true,
            ShowGstDetails = true,
            ShowBarcodeQr = false,
            PreviewBeforePrint = false,
            AutoPrint = true,
            DuplicateWatermarkText = "DUPLICATE",
            HeaderText = "Shaarada Pharmacy",
            FooterText = "Legacy of Trust. Future of Care."
        },
        PrintProfileType.Wholesale => new PrintConfiguration
        {
            ProfileType = PrintProfileType.Wholesale,
            PaperSize = PaperSizeOption.A4,
            Orientation = PaperOrientation.Portrait,
            Copies = 1,
            MarginTopMm = 8m,
            MarginRightMm = 8m,
            MarginBottomMm = 8m,
            MarginLeftMm = 8m,
            FontScale = PrintFontScale.Normal,
            ShowLogo = true,
            ShowAiPharmacistIcon = false,
            ShowGstDetails = true,
            ShowBarcodeQr = false,
            PreviewBeforePrint = true,
            AutoPrint = false,
            DuplicateWatermarkText = "DUPLICATE",
            HeaderText = "Shaarada Pharmacy",
            FooterText = "Legacy of Trust. Future of Care."
        },
        _ => new PrintConfiguration
        {
            ProfileType = profileType,
            PaperSize = PaperSizeOption.Thermal80mm,
            Orientation = PaperOrientation.Portrait,
            Copies = 1,
            MarginTopMm = 2m,
            MarginRightMm = 2m,
            MarginBottomMm = 2m,
            MarginLeftMm = 2m,
            FontScale = PrintFontScale.Small,
            ShowLogo = false,
            ShowAiPharmacistIcon = false,
            ShowGstDetails = false,
            ShowBarcodeQr = true,
            PreviewBeforePrint = true,
            AutoPrint = false,
            DuplicateWatermarkText = "DUPLICATE"
        }
    };

    public void Update(
        PaperSizeOption paperSize,
        PaperOrientation orientation,
        int copies,
        decimal marginTopMm,
        decimal marginRightMm,
        decimal marginBottomMm,
        decimal marginLeftMm,
        PrintFontScale fontScale,
        bool showLogo,
        bool showAiPharmacistIcon,
        bool showGstDetails,
        bool showBarcodeQr,
        bool previewBeforePrint,
        bool autoPrint,
        string duplicateWatermarkText,
        string? headerText,
        string? footerText,
        string? customTerms,
        Guid? defaultPrinterProfileId)
    {
        if (copies < 1)
            throw new ArgumentOutOfRangeException(nameof(copies), "Copies must be at least 1.");

        if (marginTopMm < 0m || marginRightMm < 0m || marginBottomMm < 0m || marginLeftMm < 0m)
            throw new ArgumentOutOfRangeException(nameof(marginTopMm), "Margins cannot be negative.");

        PaperSize = paperSize;
        Orientation = orientation;
        Copies = copies;
        MarginTopMm = marginTopMm;
        MarginRightMm = marginRightMm;
        MarginBottomMm = marginBottomMm;
        MarginLeftMm = marginLeftMm;
        FontScale = fontScale;
        ShowLogo = showLogo;
        ShowAiPharmacistIcon = showAiPharmacistIcon;
        ShowGstDetails = showGstDetails;
        ShowBarcodeQr = showBarcodeQr;
        PreviewBeforePrint = previewBeforePrint;
        AutoPrint = autoPrint;
        DuplicateWatermarkText = string.IsNullOrWhiteSpace(duplicateWatermarkText)
            ? "DUPLICATE"
            : duplicateWatermarkText.Trim();
        HeaderText = string.IsNullOrWhiteSpace(headerText) ? null : headerText.Trim();
        FooterText = string.IsNullOrWhiteSpace(footerText) ? null : footerText.Trim();
        CustomTerms = string.IsNullOrWhiteSpace(customTerms) ? null : customTerms.Trim();
        DefaultPrinterProfileId = defaultPrinterProfileId == Guid.Empty ? null : defaultPrinterProfileId;
    }
}
