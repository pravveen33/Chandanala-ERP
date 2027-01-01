namespace Chandanala.ERP.Web.Services.DocIntel;

/// <summary>
/// Configuration options bound to the <c>DocIntel:Scanner</c> section for direct local NAPS2 CLI scanning
/// (WIA for USB scanners / eSCL for Wi-Fi scanners).
/// </summary>
public sealed class Naps2ScannerOptions
{
    public const string SectionName = "DocIntel:Scanner";
    public const string DefaultDriver = "naps2";
    public const string DefaultNaps2Path = @"C:\Program Files\NAPS2\NAPS2.Console.exe";
    public const string DefaultWatchFolder = @"D:\ERP\Scans\Inbox";

    public bool Enabled { get; set; }

    public string Driver { get; set; } = DefaultDriver;

    public string Naps2Path { get; set; } = DefaultNaps2Path;

    /// <summary>
    /// Scanner backend driver: <c>"wia"</c> (USB), <c>"escl"</c> (Wi-Fi / AirScan), or <c>"twain"</c>.
    /// </summary>
    public string DeviceDriver { get; set; } = "wia";

    public string DeviceName { get; set; } = string.Empty;

    /// <summary>
    /// Scan source: <c>"glass"</c> (flatbed) or <c>"feeder"</c> (ADF).
    /// </summary>
    public string Source { get; set; } = "glass";

    public int Dpi { get; set; } = 300;

    /// <summary>
    /// Bit depth: <c>"gray"</c>, <c>"color"</c>, or <c>"bw"</c>.
    /// </summary>
    public string BitDepth { get; set; } = "gray";

    public string WatchFolder { get; set; } = DefaultWatchFolder;
}
