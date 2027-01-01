namespace Chandanala.ERP.Application.DocIntel.Services;

public sealed record ScannerBridgeScanResult(
    bool Success,
    byte[]? Content,
    string? FileName,
    string? ContentType,
    string? ErrorMessage);

/// <summary>
/// Abstraction for triggering a scan from a local printer/scanner HTTP bridge.
/// Implementations must degrade gracefully when no bridge URL is configured.
/// </summary>
public interface IScannerBridgeClient
{
    bool IsConfigured { get; }

    Task<ScannerBridgeScanResult> ScanAsync(CancellationToken ct = default);
}
