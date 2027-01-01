using System.Diagnostics;
using Chandanala.ERP.Application.DocIntel.Services;
using Microsoft.Extensions.Options;

namespace Chandanala.ERP.Web.Services.DocIntel;

/// <summary>
/// Local NAPS2 CLI implementation of <see cref="IScannerBridgeClient"/> supporting WIA (USB) and eSCL (Wi-Fi).
/// Invokes <c>NAPS2.Console.exe</c> strictly via <see cref="ProcessStartInfo.ArgumentList"/> with no shell interpolation.
/// </summary>
public sealed class Naps2ScannerBridgeClient : IScannerBridgeClient
{
    public static readonly TimeSpan DefaultScanTimeout = TimeSpan.FromSeconds(60);

    private static readonly HashSet<string> AllowedDeviceDrivers = new(StringComparer.OrdinalIgnoreCase)
    {
        "wia",
        "escl"
    };

    private static readonly HashSet<string> AllowedSources = new(StringComparer.OrdinalIgnoreCase)
    {
        "glass",
        "feeder"
    };

    private static readonly HashSet<string> AllowedBitDepths = new(StringComparer.OrdinalIgnoreCase)
    {
        "gray",
        "color",
        "bw"
    };

    private readonly Naps2ScannerOptions _options;
    private readonly ILogger<Naps2ScannerBridgeClient> _logger;
    private readonly Func<string, bool> _fileExists;
    private readonly TimeSpan _timeout;

    public Naps2ScannerBridgeClient(
        IOptions<Naps2ScannerOptions> options,
        ILogger<Naps2ScannerBridgeClient> logger,
        Func<string, bool>? fileExists = null,
        TimeSpan? timeout = null)
    {
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _fileExists = fileExists ?? File.Exists;
        _timeout = timeout ?? DefaultScanTimeout;
    }

    public bool IsConfigured =>
        _options.Enabled &&
        !string.IsNullOrWhiteSpace(_options.Naps2Path) &&
        _fileExists(_options.Naps2Path) &&
        !string.IsNullOrWhiteSpace(_options.DeviceName);

    public static IReadOnlyList<string> BuildScanArguments(Naps2ScannerOptions options, string outputPdfPath)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(outputPdfPath))
        {
            throw new ArgumentException("Output PDF path is required.", nameof(outputPdfPath));
        }

        var deviceDriver = NormalizeOrDefault(options.DeviceDriver, AllowedDeviceDrivers, "wia");
        var source = NormalizeOrDefault(options.Source, AllowedSources, "glass");
        var bitDepth = NormalizeOrDefault(options.BitDepth, AllowedBitDepths, "gray");
        var dpi = Math.Clamp(options.Dpi <= 0 ? 300 : options.Dpi, 75, 1200);

        return
        [
            "-o", outputPdfPath,
            "--driver", deviceDriver,
            "--device", options.DeviceName.Trim(),
            "--source", source,
            "--dpi", dpi.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "--bitdepth", bitDepth,
            "--pagesize", "a4",
            "--force"
        ];
    }

    public static IReadOnlyList<string> BuildListDevicesArguments(string driver)
    {
        var normalizedDriver = NormalizeOrDefault(driver, AllowedDeviceDrivers, "wia");
        return ["--listdevices", "--driver", normalizedDriver];
    }

    public async Task<ScannerBridgeScanResult> ScanAsync(CancellationToken ct = default)
    {
        if (!IsConfigured)
        {
            return new ScannerBridgeScanResult(
                false,
                null,
                null,
                null,
                "NAPS2 scanner is not configured. Enable DocIntel:Scanner:Enabled, verify Naps2Path exists, and set DeviceName via user-secrets.");
        }

        var fileName = $"naps2-scan-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.pdf";
        var tempPdfPath = Path.Combine(Path.GetTempPath(), fileName);

        try
        {
            var args = BuildScanArguments(_options, tempPdfPath);
            var startInfo = CreateStartInfo(_options.Naps2Path, args);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(_timeout);

            using var process = new Process { StartInfo = startInfo };
            if (!process.Start())
            {
                return new ScannerBridgeScanResult(false, null, null, null, "Failed to launch NAPS2.Console.exe.");
            }

            var stdOutTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
            var stdErrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);

            try
            {
                await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                TryKillProcess(process);
                return new ScannerBridgeScanResult(
                    false,
                    null,
                    null,
                    null,
                    ct.IsCancellationRequested
                        ? "Scanner operation was cancelled."
                        : $"NAPS2 scan timed out after {(int)_timeout.TotalSeconds} seconds.");
            }

            var stdErr = await stdErrTask.ConfigureAwait(false);
            _ = await stdOutTask.ConfigureAwait(false);

            if (process.ExitCode != 0)
            {
                _logger.LogWarning("NAPS2 exited with code {ExitCode}: {StdErr}", process.ExitCode, stdErr);
                return new ScannerBridgeScanResult(
                    false,
                    null,
                    null,
                    null,
                    $"NAPS2 scan failed (exit code {process.ExitCode}). Check scanner power, connection, and DeviceName.");
            }

            return await ReadAndValidateOutputAsync(tempPdfPath, Path.GetFileName(tempPdfPath), ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unexpected error while invoking NAPS2 scanner.");
            return new ScannerBridgeScanResult(
                false,
                null,
                null,
                null,
                "Unexpected error while scanning with NAPS2. Ensure the scanner is connected and try again.");
        }
        finally
        {
            TryDeleteTempFile(tempPdfPath);
        }
    }

    public async Task<IReadOnlyList<string>> ListDevicesAsync(string driver, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.Naps2Path) || !_fileExists(_options.Naps2Path))
        {
            return [];
        }

        var args = BuildListDevicesArguments(driver);
        var startInfo = CreateStartInfo(_options.Naps2Path, args);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(30));

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
        {
            return [];
        }

        var stdOutTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
        var stdErrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);

        try
        {
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            TryKillProcess(process);
            return [];
        }

        var stdOut = await stdOutTask.ConfigureAwait(false);
        _ = await stdErrTask.ConfigureAwait(false);

        if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(stdOut))
        {
            return [];
        }

        return stdOut
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static async Task<ScannerBridgeScanResult> ReadAndValidateOutputAsync(
        string filePath,
        string fileName,
        CancellationToken ct = default,
        long maxUploadBytes = DocIntelFileValidator.MaxUploadBytes)
    {
        if (!File.Exists(filePath))
        {
            return new ScannerBridgeScanResult(false, null, null, null, "Scanner did not produce an output PDF file.");
        }

        var info = new FileInfo(filePath);
        var preCheck = DocIntelFileValidator.Validate(fileName, "application/pdf", info.Length, maxUploadBytes);
        if (!preCheck.IsValid)
        {
            return new ScannerBridgeScanResult(false, null, null, null, preCheck.ErrorMessage);
        }

        var bytes = await File.ReadAllBytesAsync(filePath, ct).ConfigureAwait(false);
        var validation = DocIntelFileValidator.Validate(fileName, "application/pdf", bytes.LongLength, maxUploadBytes);
        if (!validation.IsValid)
        {
            return new ScannerBridgeScanResult(false, null, null, null, validation.ErrorMessage);
        }

        return new ScannerBridgeScanResult(true, bytes, fileName, validation.ResolvedContentType, null);
    }

    private static ProcessStartInfo CreateStartInfo(string executablePath, IReadOnlyList<string> arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach (var arg in arguments)
        {
            startInfo.ArgumentList.Add(arg);
        }

        return startInfo;
    }

    private static string NormalizeOrDefault(string? value, HashSet<string> allowed, string fallback)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            var trimmed = value.Trim().ToLowerInvariant();
            if (allowed.Contains(trimmed))
            {
                return trimmed;
            }
        }

        return fallback;
    }

    private static void TryKillProcess(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Ignore cleanup failures after timeout/cancellation.
        }
    }

    private static void TryDeleteTempFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Ignore temp file cleanup failures.
        }
    }
}
