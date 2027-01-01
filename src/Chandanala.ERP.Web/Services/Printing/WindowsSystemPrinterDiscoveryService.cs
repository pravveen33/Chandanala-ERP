using System.Diagnostics;
using System.Text.Json;
using Chandanala.ERP.Application.Core.Printing;

namespace Chandanala.ERP.Web.Services.Printing;

/// <summary>
/// Enumerates installed Windows printers via a read-only PowerShell CIM query (<c>Win32_Printer</c>),
/// marking the OS default printer with <see cref="SystemPrinterInfo.IsDefault"/> and failing softly on errors.
/// </summary>
public sealed class WindowsSystemPrinterDiscoveryService : ISystemPrinterDiscoveryService
{
    private readonly ILogger<WindowsSystemPrinterDiscoveryService> _logger;

    public WindowsSystemPrinterDiscoveryService(ILogger<WindowsSystemPrinterDiscoveryService> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<IReadOnlyList<SystemPrinterInfo>> ListPrintersAsync(CancellationToken ct = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return [];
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
            startInfo.ArgumentList.Add(
                "Get-CimInstance -ClassName Win32_Printer | Select-Object Name,Default,Network,PortName,DriverName | ConvertTo-Json -Compress");

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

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
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                    }
                }
                catch
                {
                    // Ignore kill failures on timeout.
                }

                return [];
            }

            var stdOut = await stdOutTask.ConfigureAwait(false);
            _ = await stdErrTask.ConfigureAwait(false);

            if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(stdOut))
            {
                return [];
            }

            return ParsePrintersJson(stdOut);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unable to enumerate installed Windows printers; returning empty list.");
            return [];
        }
    }

    public static IReadOnlyList<SystemPrinterInfo> ParsePrintersJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var list = new List<SystemPrinterInfo>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var element in doc.RootElement.EnumerateArray())
                {
                    TryAddPrinter(element, list, seen);
                }
            }
            else if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                TryAddPrinter(doc.RootElement, list, seen);
            }

            return list
                .OrderByDescending(p => p.IsDefault)
                .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static SystemPrinterInfo? ResolveDefaultPrinter(
        IReadOnlyList<SystemPrinterInfo> printers,
        string? configuredOverrideName = null)
    {
        if (printers.Count == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(configuredOverrideName))
        {
            var match = printers.FirstOrDefault(p =>
                p.Name.Equals(configuredOverrideName.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return match;
            }
        }

        return printers.FirstOrDefault(p => p.IsDefault) ?? printers[0];
    }

    private static void TryAddPrinter(
        JsonElement element,
        List<SystemPrinterInfo> list,
        HashSet<string> seen)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        if (!element.TryGetProperty("Name", out var nameProp) || nameProp.ValueKind != JsonValueKind.String)
        {
            return;
        }

        var name = nameProp.GetString()?.Trim();
        if (string.IsNullOrWhiteSpace(name) || !seen.Add(name))
        {
            return;
        }

        var isDefault = element.TryGetProperty("Default", out var defProp) && defProp.ValueKind == JsonValueKind.True;
        var isNetwork = element.TryGetProperty("Network", out var netProp) && netProp.ValueKind == JsonValueKind.True;
        var portName = element.TryGetProperty("PortName", out var portProp) && portProp.ValueKind == JsonValueKind.String
            ? portProp.GetString()
            : null;
        var driverName = element.TryGetProperty("DriverName", out var drvProp) && drvProp.ValueKind == JsonValueKind.String
            ? drvProp.GetString()
            : null;

        list.Add(new SystemPrinterInfo(name, isDefault, isNetwork, portName, driverName, SupportsDuplex: false));
    }
}
