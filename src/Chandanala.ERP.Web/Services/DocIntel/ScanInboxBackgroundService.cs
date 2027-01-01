using Microsoft.Extensions.Options;

namespace Chandanala.ERP.Web.Services.DocIntel;

/// <summary>
/// Optional background watcher for <c>DocIntel:ScanInboxPath</c>.
/// Remains completely disabled when no folder path is configured.
/// </summary>
public sealed class ScanInboxBackgroundService : BackgroundService
{
    private readonly ScanInboxProcessor _processor;
    private readonly ScanInboxOptions _options;
    private readonly ILogger<ScanInboxBackgroundService> _logger;

    public ScanInboxBackgroundService(
        ScanInboxProcessor processor,
        IOptions<ScanInboxOptions> options,
        ILogger<ScanInboxBackgroundService> logger)
    {
        _processor = processor ?? throw new ArgumentNullException(nameof(processor));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var inboxPath = _options.ScanInboxPath?.Trim();
        if (string.IsNullOrWhiteSpace(inboxPath))
        {
            _logger.LogInformation("DocIntel Scan Inbox watcher is disabled (DocIntel:ScanInboxPath is empty).");
            return;
        }

        var intervalSeconds = Math.Clamp(_options.PollIntervalSeconds, 2, 300);
        _logger.LogInformation(
            "DocIntel Scan Inbox watcher started for '{InboxPath}' (poll interval: {IntervalSeconds}s).",
            inboxPath,
            intervalSeconds);

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(intervalSeconds));
        do
        {
            try
            {
                await _processor.ProcessOnceAsync(inboxPath, _options.DefaultTenantId, stoppingToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "DocIntel Scan Inbox watcher encountered an error while polling '{InboxPath}'.", inboxPath);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }
}
