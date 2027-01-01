namespace Chandanala.ERP.Application.Core.Printing;

public sealed record SystemPrinterInfo(
    string Name,
    bool IsDefault,
    bool IsNetwork,
    string? PortName,
    string? DriverName,
    bool SupportsDuplex);

public sealed record SystemPrintPreferences(
    string? PrinterName = null,
    string PaperSize = "A4",
    string Orientation = "Portrait",
    string ColorMode = "Color",
    int Copies = 1,
    string Duplex = "None");

/// <summary>
/// Read-only discovery of installed OS printers with Windows default printer detection.
/// Implementations must degrade gracefully to an empty list when unavailable.
/// </summary>
public interface ISystemPrinterDiscoveryService
{
    Task<IReadOnlyList<SystemPrinterInfo>> ListPrintersAsync(CancellationToken ct = default);
}
