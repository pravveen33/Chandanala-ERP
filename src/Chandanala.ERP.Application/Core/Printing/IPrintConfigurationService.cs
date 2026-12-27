using Chandanala.ERP.Domain.Core;

namespace Chandanala.ERP.Application.Core.Printing;

public sealed record PrintConfigurationInput(
    PrintProfileType ProfileType,
    PaperSizeOption PaperSize,
    PaperOrientation Orientation,
    int Copies,
    decimal MarginTopMm,
    decimal MarginRightMm,
    decimal MarginBottomMm,
    decimal MarginLeftMm,
    PrintFontScale FontScale,
    bool ShowLogo,
    bool ShowAiPharmacistIcon,
    bool ShowGstDetails,
    bool ShowBarcodeQr,
    bool PreviewBeforePrint,
    bool AutoPrint,
    string DuplicateWatermarkText,
    string? HeaderText,
    string? FooterText,
    string? CustomTerms,
    Guid? DefaultPrinterProfileId);

public sealed record PrinterProfileInput(
    Guid? Id,
    string Name,
    PrinterCategory Category,
    string LocationRole,
    PrinterConnectionType ConnectionType,
    PaperSizeOption PaperSize,
    bool IsDefault,
    string PrintQuality,
    bool IsEnabled);

public interface IPrintConfigurationService
{
    Task<PrintConfiguration> GetConfigurationAsync(
        PrintProfileType profileType,
        CancellationToken cancellationToken = default);

    Task<PrintConfiguration> SaveConfigurationAsync(
        PrintConfigurationInput input,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PrinterProfile>> ListPrintersAsync(
        CancellationToken cancellationToken = default);

    Task<PrinterProfile> SavePrinterAsync(
        PrinterProfileInput input,
        CancellationToken cancellationToken = default);

    Task<PrinterProfile> SetPrinterEnabledAsync(
        Guid printerId,
        bool isEnabled,
        CancellationToken cancellationToken = default);
}
