using Chandanala.ERP.Application.DocIntel.Services;

namespace Chandanala.ERP.Web.Services.DocIntel;

/// <summary>
/// HTTP client for an optional local printer/scanner bridge configured via <c>DocIntel:ScannerBridgeUrl</c>.
/// </summary>
public sealed class HttpScannerBridgeClient : IScannerBridgeClient
{
    public const string HttpClientName = "DocIntelScannerBridge";
    public const string BridgeUrlConfigKey = "DocIntel:ScannerBridgeUrl";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly Uri? _bridgeUri;
    private readonly ILogger<HttpScannerBridgeClient> _logger;

    public HttpScannerBridgeClient(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<HttpScannerBridgeClient> logger)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        ArgumentNullException.ThrowIfNull(configuration);
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        var rawUrl = configuration[BridgeUrlConfigKey]?.Trim();
        if (!string.IsNullOrWhiteSpace(rawUrl) &&
            Uri.TryCreate(rawUrl, UriKind.Absolute, out var parsed) &&
            (parsed.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
             parsed.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            _bridgeUri = parsed;
        }
    }

    public bool IsConfigured => _bridgeUri is not null;

    public Task<IReadOnlyList<ScannerDeviceInfo>> ListDevicesAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<ScannerDeviceInfo>>([]);

    public Task<ScannerBridgeScanResult> ScanAsync(ScannerScanOptions options, CancellationToken ct = default)
        => ScanAsync(ct);

    public async Task<ScannerBridgeScanResult> ScanAsync(CancellationToken ct = default)
    {
        if (_bridgeUri is null)
        {
            return new ScannerBridgeScanResult(
                false,
                null,
                null,
                null,
                "No local scanner bridge is configured (set DocIntel:ScannerBridgeUrl to enable direct printer scanning).");
        }

        try
        {
            var client = _httpClientFactory.CreateClient(HttpClientName);
            client.Timeout = TimeSpan.FromSeconds(45);

            var endpoint = new Uri(_bridgeUri.ToString().TrimEnd('/') + "/scan");
            using var response = await client.PostAsync(endpoint, content: null, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new ScannerBridgeScanResult(
                    false,
                    null,
                    null,
                    null,
                    $"Scanner bridge returned HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).");
            }

            var mediaType = response.Content.Headers.ContentType?.MediaType;
            var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                ?? $"scan-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}.pdf";

            await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            long total = 0;
            int read;
            while ((read = await stream.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
            {
                total += read;
                if (total > DocIntelFileValidator.MaxUploadBytes)
                {
                    return new ScannerBridgeScanResult(
                        false,
                        null,
                        null,
                        null,
                        $"Scanned file exceeds maximum allowed size of {DocIntelFileValidator.MaxUploadBytes} bytes.");
                }

                await buffer.WriteAsync(chunk.AsMemory(0, read), ct).ConfigureAwait(false);
            }

            var validation = DocIntelFileValidator.Validate(fileName, mediaType, buffer.Length);
            if (!validation.IsValid)
            {
                return new ScannerBridgeScanResult(false, null, null, null, validation.ErrorMessage);
            }

            return new ScannerBridgeScanResult(
                true,
                buffer.ToArray(),
                Path.GetFileName(fileName),
                validation.ResolvedContentType,
                null);
        }
        catch (OperationCanceledException)
        {
            return new ScannerBridgeScanResult(false, null, null, null, "Scanner request timed out or was cancelled.");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Local scanner bridge request failed.");
            return new ScannerBridgeScanResult(
                false,
                null,
                null,
                null,
                "Could not reach the local scanner bridge. Ensure the printer/scanner helper is running.");
        }
    }
}
