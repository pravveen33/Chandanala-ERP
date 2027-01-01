namespace Chandanala.ERP.Web.Services.DocIntel;

public sealed class ScanInboxOptions
{
    public const string SectionName = "DocIntel";

    /// <summary>
    /// Optional watch-folder path for printer/scanner drop-ins. Empty or whitespace disables the watcher.
    /// </summary>
    public string? ScanInboxPath { get; set; }

    /// <summary>
    /// Poll interval in seconds when <see cref="ScanInboxPath"/> is configured.
    /// </summary>
    public int PollIntervalSeconds { get; set; } = 10;

    /// <summary>
    /// Optional tenant UUID bound when background inbox ingestion runs. Remains fail-closed when null.
    /// </summary>
    public Guid? DefaultTenantId { get; set; }
}
