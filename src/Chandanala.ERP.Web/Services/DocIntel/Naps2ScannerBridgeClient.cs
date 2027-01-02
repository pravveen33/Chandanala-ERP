using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Chandanala.ERP.Application.DocIntel.Services;
using Microsoft.Extensions.Options;

namespace Chandanala.ERP.Web.Services.DocIntel;

/// <summary>
/// Local NAPS2 CLI implementation of <see cref="IScannerBridgeClient"/> supporting WIA (USB), TWAIN, and eSCL (Wi-Fi).
/// Invokes <c>NAPS2.Console.exe</c> strictly via <see cref="ProcessStartInfo.ArgumentList"/> with no shell interpolation.
/// </summary>
public sealed class Naps2ScannerBridgeClient : IScannerBridgeClient
{
    public const int MaxErrorDetailLength = 200;
    public static readonly TimeSpan DefaultScanTimeout = TimeSpan.FromSeconds(60);

    private static readonly Regex LocalPathRegex = new(
        @"(?:[A-Za-z]:\\|\\\\)[^\s""',;]+",
        RegexOptions.Compiled);

    private static readonly string[] DiscoveryDrivers = ["wia", "twain", "escl"];

    private static readonly HashSet<string> AllowedDeviceDrivers = new(StringComparer.OrdinalIgnoreCase)
    {
        "wia",
        "escl",
        "twain"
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

    private static readonly HashSet<string> AllowedPageSizes = new(StringComparer.OrdinalIgnoreCase)
    {
        "a4",
        "a5",
        "letter",
        "legal"
    };

    private readonly Naps2ScannerOptions _options;
    private readonly ILogger<Naps2ScannerBridgeClient> _logger;
    private readonly Func<string, bool> _fileExists;
    private readonly Func<string?> _defaultPrinterProvider;
    private readonly TimeSpan _timeout;

    public Naps2ScannerBridgeClient(
        IOptions<Naps2ScannerOptions> options,
        ILogger<Naps2ScannerBridgeClient> logger,
        Func<string, bool>? fileExists = null,
        TimeSpan? timeout = null,
        Func<string?>? defaultPrinterProvider = null)
    {
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _fileExists = fileExists ?? File.Exists;
        _timeout = timeout ?? DefaultScanTimeout;
        _defaultPrinterProvider = defaultPrinterProvider ?? TryGetWindowsDefaultPrinterName;
    }

    public bool IsConfigured =>
        _options.Enabled &&
        !string.IsNullOrWhiteSpace(_options.Naps2Path) &&
        _fileExists(_options.Naps2Path);

    public static IReadOnlyList<string> BuildScanArguments(
        Naps2ScannerOptions options,
        string outputPdfPath,
        ScannerScanOptions? scanOverride = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(outputPdfPath))
        {
            throw new ArgumentException("Output PDF path is required.", nameof(outputPdfPath));
        }

        var rawDriver = !string.IsNullOrWhiteSpace(scanOverride?.DeviceDriver)
            ? scanOverride.DeviceDriver
            : options.DeviceDriver;
        var rawDevice = !string.IsNullOrWhiteSpace(scanOverride?.DeviceName)
            ? scanOverride.DeviceName
            : options.DeviceName;
        var rawSource = !string.IsNullOrWhiteSpace(scanOverride?.Source)
            ? scanOverride.Source
            : options.Source;
        var rawDpi = scanOverride is not null && scanOverride.Dpi > 0
            ? scanOverride.Dpi
            : options.Dpi;
        var rawBitDepth = !string.IsNullOrWhiteSpace(scanOverride?.BitDepth)
            ? scanOverride.BitDepth
            : options.BitDepth;
        var rawPageSize = scanOverride?.PageSize;

        var deviceDriver = NormalizeOrDefault(rawDriver, AllowedDeviceDrivers, "wia");
        var source = NormalizeOrDefault(rawSource, AllowedSources, "glass");
        var bitDepth = NormalizeOrDefault(rawBitDepth, AllowedBitDepths, "gray");
        var pageSize = NormalizeOrDefault(rawPageSize, AllowedPageSizes, "a4");
        var dpi = Math.Clamp(rawDpi <= 0 ? 300 : rawDpi, 75, 1200);

        return
        [
            "-o", outputPdfPath,
            "--driver", deviceDriver,
            "--device", (rawDevice ?? string.Empty).Trim(),
            "--source", source,
            "--dpi", dpi.ToString(CultureInfo.InvariantCulture),
            "--bitdepth", bitDepth,
            "--pagesize", pageSize,
            "--force"
        ];
    }

    public static IReadOnlyList<string> BuildListDevicesArguments(string driver)
    {
        var normalizedDriver = NormalizeOrDefault(driver, AllowedDeviceDrivers, "wia");
        return ["--listdevices", "--driver", normalizedDriver];
    }

    public static IReadOnlyList<ScannerDeviceInfo> BuildDeviceList(
        IReadOnlyList<(string Driver, IReadOnlyList<string> Names)> driverResults,
        string? configuredDeviceName,
        string? configuredDriver,
        string? windowsDefaultPrinterName)
    {
        ArgumentNullException.ThrowIfNull(driverResults);

        var dedup = new List<(string Name, string Driver)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (driver, names) in driverResults)
        {
            var normalizedDriver = NormalizeOrDefault(driver, AllowedDeviceDrivers, "wia");
            foreach (var rawName in names)
            {
                var trimmedName = rawName?.Trim();
                if (string.IsNullOrWhiteSpace(trimmedName))
                {
                    continue;
                }

                var key = $"{normalizedDriver}|{trimmedName}";
                if (seen.Add(key))
                {
                    dedup.Add((trimmedName, normalizedDriver));
                }
            }
        }

        if (dedup.Count == 0)
        {
            return [];
        }

        var defaultIndex = ResolveDefaultDeviceIndex(
            dedup,
            configuredDeviceName,
            configuredDriver,
            windowsDefaultPrinterName);

        var results = new List<ScannerDeviceInfo>(dedup.Count);
        for (var i = 0; i < dedup.Count; i++)
        {
            results.Add(new ScannerDeviceInfo(dedup[i].Name, dedup[i].Driver, i == defaultIndex));
        }

        return results;
    }

    public async Task<IReadOnlyList<ScannerDeviceInfo>> ListDevicesAsync(CancellationToken ct = default)
    {
        if (!IsConfigured)
        {
            return [];
        }

        var collected = new List<(string Driver, IReadOnlyList<string> Names)>(DiscoveryDrivers.Length);
        foreach (var driver in DiscoveryDrivers)
        {
            ct.ThrowIfCancellationRequested();
            var names = await ListDevicesAsync(driver, ct).ConfigureAwait(false);
            if (names.Count > 0)
            {
                collected.Add((driver, names));
            }
        }

        var windowsDefault = _defaultPrinterProvider();
        return BuildDeviceList(collected, _options.DeviceName, _options.DeviceDriver, windowsDefault);
    }

    public Task<ScannerBridgeScanResult> ScanAsync(CancellationToken ct = default)
        => ScanAsync(
            new ScannerScanOptions(
                DeviceName: _options.DeviceName,
                DeviceDriver: _options.DeviceDriver,
                Source: _options.Source,
                Dpi: _options.Dpi,
                BitDepth: _options.BitDepth,
                PageSize: "a4"),
            ct);

    public async Task<ScannerBridgeScanResult> ScanAsync(ScannerScanOptions options, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!IsConfigured)
        {
            return new ScannerBridgeScanResult(
                false,
                null,
                null,
                null,
                "NAPS2 scanner is not configured. Enable DocIntel:Scanner:Enabled and verify Naps2Path exists.");
        }

        var effectiveOptions = options;
        if (string.IsNullOrWhiteSpace(effectiveOptions.DeviceName))
        {
            if (!string.IsNullOrWhiteSpace(_options.DeviceName))
            {
                effectiveOptions = effectiveOptions with
                {
                    DeviceName = _options.DeviceName,
                    DeviceDriver = string.IsNullOrWhiteSpace(effectiveOptions.DeviceDriver)
                        ? _options.DeviceDriver
                        : effectiveOptions.DeviceDriver
                };
            }
            else
            {
                var devices = await ListDevicesAsync(ct).ConfigureAwait(false);
                var chosen = devices.FirstOrDefault(d => d.IsDefault) ?? devices.FirstOrDefault();
                if (chosen is null)
                {
                    return new ScannerBridgeScanResult(
                        false,
                        null,
                        null,
                        null,
                        "No scanners were detected by NAPS2 (WIA/TWAIN/eSCL). Check scanner power and USB/Wi-Fi connection.");
                }

                effectiveOptions = effectiveOptions with
                {
                    DeviceName = chosen.Name,
                    DeviceDriver = chosen.Driver
                };
            }
        }

        var fileName = $"naps2-scan-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.pdf";
        var tempPdfPath = Path.Combine(Path.GetTempPath(), fileName);

        try
        {
            var args = BuildScanArguments(_options, tempPdfPath, effectiveOptions);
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
            var stdOut = await stdOutTask.ConfigureAwait(false);

            if (process.ExitCode != 0)
            {
                _logger.LogWarning("NAPS2 exited with code {ExitCode}: {StdErr} {StdOut}", process.ExitCode, stdErr, stdOut);
                return new ScannerBridgeScanResult(
                    false,
                    null,
                    null,
                    null,
                    FormatErrorMessage(process.ExitCode, stdErr, stdOut));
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

    public static string FormatErrorMessage(int exitCode, string? stdErr, string? stdOut)
    {
        var raw = !string.IsNullOrWhiteSpace(stdErr) ? stdErr : stdOut;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return $"NAPS2 scan failed (exit code {exitCode}). Check scanner power, connection, and DeviceName.";
        }

        var singleLine = string.Join(
            ' ',
            raw.Split(['\r', '\n', '\t', ' '], StringSplitOptions.RemoveEmptyEntries));
        var sanitized = LocalPathRegex.Replace(singleLine, "[path]");

        if (sanitized.Length > MaxErrorDetailLength)
        {
            sanitized = string.Concat(sanitized.AsSpan(0, MaxErrorDetailLength - 1).TrimEnd(), "…");
        }

        return $"NAPS2 scan failed (exit code {exitCode}): {sanitized}";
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

    private static int ResolveDefaultDeviceIndex(
        IReadOnlyList<(string Name, string Driver)> devices,
        string? configuredDeviceName,
        string? configuredDriver,
        string? windowsDefaultPrinterName)
    {
        if (!string.IsNullOrWhiteSpace(configuredDeviceName))
        {
            var trimmedName = configuredDeviceName.Trim();
            var trimmedDriver = configuredDriver?.Trim();

            if (!string.IsNullOrWhiteSpace(trimmedDriver))
            {
                for (var i = 0; i < devices.Count; i++)
                {
                    if (devices[i].Name.Equals(trimmedName, StringComparison.OrdinalIgnoreCase) &&
                        devices[i].Driver.Equals(trimmedDriver, StringComparison.OrdinalIgnoreCase))
                    {
                        return i;
                    }
                }
            }

            for (var i = 0; i < devices.Count; i++)
            {
                if (devices[i].Name.Equals(trimmedName, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(windowsDefaultPrinterName))
        {
            var winDefault = windowsDefaultPrinterName.Trim();
            for (var i = 0; i < devices.Count; i++)
            {
                if (devices[i].Name.Equals(winDefault, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            for (var i = 0; i < devices.Count; i++)
            {
                if (devices[i].Name.Contains(winDefault, StringComparison.OrdinalIgnoreCase) ||
                    winDefault.Contains(devices[i].Name, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
        }

        return 0;
    }

    private static string? TryGetWindowsDefaultPrinterName()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            startInfo.ArgumentList.Add("-NoProfile");
            startInfo.ArgumentList.Add("-NonInteractive");
            startInfo.ArgumentList.Add("-Command");
            startInfo.ArgumentList.Add("(Get-CimInstance -ClassName Win32_Printer -Filter 'Default = TRUE' | Select-Object -First 1 -ExpandProperty Name)");

            using var process = new Process { StartInfo = startInfo };
            if (!process.Start())
            {
                return null;
            }

            if (!process.WaitForExit(3000))
            {
                TryKillProcess(process);
                return null;
            }

            if (process.ExitCode != 0)
            {
                return null;
            }

            var name = process.StandardOutput.ReadToEnd().Trim();
            return string.IsNullOrWhiteSpace(name) ? null : name;
        }
        catch
        {
            return null;
        }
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
