namespace Chandanala.ERP.Application.DocIntel.Services;

public sealed record ScannerDeviceInfo(
    string Name,
    string Driver,
    bool IsDefault);

public sealed record ScannerScanOptions(
    string? DeviceName = null,
    string? DeviceDriver = null,
    string Source = "glass",
    int Dpi = 300,
    string BitDepth = "gray",
    string PageSize = "a4");

public sealed record ScannerBridgeScanResult(
    bool Success,
    byte[]? Content,
    string? FileName,
    string? ContentType,
    string? ErrorMessage);

/// <summary>
/// Abstraction for discovering and scanning from a local printer/scanner bridge.
/// Implementations must degrade gracefully when no scanner is configured or available.
/// </summary>
public interface IScannerBridgeClient
{
    bool IsConfigured { get; }

    Task<IReadOnlyList<ScannerDeviceInfo>> ListDevicesAsync(CancellationToken ct = default);

    Task<ScannerBridgeScanResult> ScanAsync(CancellationToken ct = default);

    Task<ScannerBridgeScanResult> ScanAsync(ScannerScanOptions options, CancellationToken ct = default);
}
