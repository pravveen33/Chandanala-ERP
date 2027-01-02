using Chandanala.ERP.Application.DocIntel.Services;
using Chandanala.ERP.Web.Services.DocIntel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Chandanala.ERP.Web.Tests.DocIntel;

public sealed class Naps2ScannerBridgeClientTests
{
    [Fact]
    public void Options_HaveExpectedDefaults_AndBindFromConfiguration()
    {
        var defaults = new Naps2ScannerOptions();
        Assert.False(defaults.Enabled);
        Assert.Equal("naps2", defaults.Driver);
        Assert.Equal(@"C:\Program Files\NAPS2\NAPS2.Console.exe", defaults.Naps2Path);
        Assert.Equal("wia", defaults.DeviceDriver);
        Assert.Equal(string.Empty, defaults.DeviceName);
        Assert.Equal("glass", defaults.Source);
        Assert.Equal(300, defaults.Dpi);
        Assert.Equal("gray", defaults.BitDepth);
        Assert.Equal(@"D:\ERP\Scans\Inbox", defaults.WatchFolder);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DocIntel:Scanner:Enabled"] = "true",
                ["DocIntel:Scanner:Driver"] = "naps2",
                ["DocIntel:Scanner:Naps2Path"] = @"C:\Tools\NAPS2.Console.exe",
                ["DocIntel:Scanner:DeviceDriver"] = "escl",
                ["DocIntel:Scanner:DeviceName"] = "HP LaserJet Test",
                ["DocIntel:Scanner:Source"] = "feeder",
                ["DocIntel:Scanner:Dpi"] = "200",
                ["DocIntel:Scanner:BitDepth"] = "color",
                ["DocIntel:Scanner:WatchFolder"] = @"D:\Custom\Inbox"
            })
            .Build();

        var bound = config.GetSection(Naps2ScannerOptions.SectionName).Get<Naps2ScannerOptions>();
        Assert.NotNull(bound);
        Assert.True(bound!.Enabled);
        Assert.Equal("naps2", bound.Driver);
        Assert.Equal(@"C:\Tools\NAPS2.Console.exe", bound.Naps2Path);
        Assert.Equal("escl", bound.DeviceDriver);
        Assert.Equal("HP LaserJet Test", bound.DeviceName);
        Assert.Equal("feeder", bound.Source);
        Assert.Equal(200, bound.Dpi);
        Assert.Equal("color", bound.BitDepth);
        Assert.Equal(@"D:\Custom\Inbox", bound.WatchFolder);
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void IsConfigured_RequiresEnabledAndExistingPath(
        bool enabled,
        bool pathExists,
        bool expected)
    {
        var options = Options.Create(new Naps2ScannerOptions
        {
            Enabled = enabled,
            Naps2Path = @"C:\Program Files\NAPS2\NAPS2.Console.exe",
            DeviceName = string.Empty
        });

        var client = new Naps2ScannerBridgeClient(
            options,
            NullLogger<Naps2ScannerBridgeClient>.Instance,
            fileExists: _ => pathExists);

        Assert.Equal(expected, client.IsConfigured);
    }

    [Fact]
    public void BuildScanArguments_WithCustomScannerScanOptions_AppliesOverrides()
    {
        var defaults = new Naps2ScannerOptions
        {
            DeviceDriver = "wia",
            DeviceName = "Default Scanner",
            Source = "glass",
            Dpi = 300,
            BitDepth = "gray"
        };

        var overrideOpts = new ScannerScanOptions(
            DeviceName: "EPSON L3250 Series",
            DeviceDriver: "twain",
            Source: "feeder",
            Dpi: 600,
            BitDepth: "color",
            PageSize: "legal");

        var args = Naps2ScannerBridgeClient.BuildScanArguments(defaults, @"C:\Temp\custom.pdf", overrideOpts);

        Assert.Equal(
            [
                "-o", @"C:\Temp\custom.pdf",
                "--driver", "twain",
                "--device", "EPSON L3250 Series",
                "--source", "feeder",
                "--dpi", "600",
                "--bitdepth", "color",
                "--pagesize", "legal",
                "--force"
            ],
            args);
    }

    [Fact]
    public void BuildDeviceList_DeduplicatesAcrossDrivers_AndMarksDefaultByConfigOrWindowsPrinter()
    {
        var discovered = new List<(string Driver, IReadOnlyList<string> Names)>
        {
            ("wia", ["HP ScanJet", "HP ScanJet"]),
            ("twain", ["EPSON L3250 Series"]),
            ("escl", ["Brother MFC Network"])
        };

        // Case 1: Match Windows default printer when no DeviceName configured
        var byWinDefault = Naps2ScannerBridgeClient.BuildDeviceList(
            discovered,
            configuredDeviceName: null,
            configuredDriver: null,
            windowsDefaultPrinterName: "EPSON L3250 Series");

        Assert.Equal(3, byWinDefault.Count);
        Assert.False(byWinDefault[0].IsDefault);
        Assert.True(byWinDefault[1].IsDefault);
        Assert.Equal("twain", byWinDefault[1].Driver);
        Assert.False(byWinDefault[2].IsDefault);

        // Case 2: Configured DeviceName wins over Windows default printer
        var byConfig = Naps2ScannerBridgeClient.BuildDeviceList(
            discovered,
            configuredDeviceName: "Brother MFC Network",
            configuredDriver: "escl",
            windowsDefaultPrinterName: "EPSON L3250 Series");

        Assert.True(byConfig[2].IsDefault);
        Assert.Single(byConfig, d => d.IsDefault);

        // Case 3: Fallback to first device when neither matches
        var byFallback = Naps2ScannerBridgeClient.BuildDeviceList(
            discovered,
            configuredDeviceName: null,
            configuredDriver: null,
            windowsDefaultPrinterName: "NonExistent Printer");

        Assert.True(byFallback[0].IsDefault);
        Assert.Single(byFallback, d => d.IsDefault);
    }

    [Fact]
    public void BuildScanArguments_ForWiaAndGlass_BuildsExpectedArgumentList()
    {
        var options = new Naps2ScannerOptions
        {
            DeviceDriver = "wia",
            DeviceName = "Canon USB Scanner",
            Source = "glass",
            Dpi = 300,
            BitDepth = "gray"
        };

        var args = Naps2ScannerBridgeClient.BuildScanArguments(options, @"C:\Temp\out.pdf");

        Assert.Equal(
            [
                "-o", @"C:\Temp\out.pdf",
                "--driver", "wia",
                "--device", "Canon USB Scanner",
                "--source", "glass",
                "--dpi", "300",
                "--bitdepth", "gray",
                "--pagesize", "a4",
                "--force"
            ],
            args);
    }

    [Fact]
    public void BuildScanArguments_ForEsclAndFeeder_BuildsExpectedArgumentList()
    {
        var options = new Naps2ScannerOptions
        {
            DeviceDriver = "escl",
            DeviceName = "Brother Wi-Fi ADF",
            Source = "feeder",
            Dpi = 200,
            BitDepth = "color"
        };

        var args = Naps2ScannerBridgeClient.BuildScanArguments(options, @"C:\Temp\adf.pdf");

        Assert.Equal(
            [
                "-o", @"C:\Temp\adf.pdf",
                "--driver", "escl",
                "--device", "Brother Wi-Fi ADF",
                "--source", "feeder",
                "--dpi", "200",
                "--bitdepth", "color",
                "--pagesize", "a4",
                "--force"
            ],
            args);
    }

    [Fact]
    public void BuildScanArguments_ForTwainAndGlass_BuildsExpectedArgumentList()
    {
        var options = new Naps2ScannerOptions
        {
            DeviceDriver = "twain",
            DeviceName = "EPSON L3250 Series",
            Source = "glass",
            Dpi = 300,
            BitDepth = "gray"
        };

        var args = Naps2ScannerBridgeClient.BuildScanArguments(options, @"C:\Temp\epson.pdf");

        Assert.Equal(
            [
                "-o", @"C:\Temp\epson.pdf",
                "--driver", "twain",
                "--device", "EPSON L3250 Series",
                "--source", "glass",
                "--dpi", "300",
                "--bitdepth", "gray",
                "--pagesize", "a4",
                "--force"
            ],
            args);
    }

    [Theory]
    [InlineData("a5", "a5")]
    [InlineData("A5", "a5")]
    [InlineData(" a5 ", "a5")]
    [InlineData("a4", "a4")]
    [InlineData("letter", "letter")]
    [InlineData("legal", "legal")]
    [InlineData("invalid", "a4")]
    public void BuildScanArguments_NormalizesPageSize(string inputPageSize, string expectedPageSize)
    {
        var defaults = new Naps2ScannerOptions
        {
            DeviceDriver = "wia",
            DeviceName = "EPSON L3250 Series",
            Source = "glass",
            Dpi = 300,
            BitDepth = "gray"
        };

        var overrideOpts = new ScannerScanOptions(
            DeviceName: "EPSON L3250 Series",
            DeviceDriver: "wia",
            Source: "glass",
            Dpi: 300,
            BitDepth: "gray",
            PageSize: inputPageSize);

        var args = Naps2ScannerBridgeClient.BuildScanArguments(defaults, @"C:\Temp\pagesize.pdf", overrideOpts);

        Assert.Equal(
            [
                "-o", @"C:\Temp\pagesize.pdf",
                "--driver", "wia",
                "--device", "EPSON L3250 Series",
                "--source", "glass",
                "--dpi", "300",
                "--bitdepth", "gray",
                "--pagesize", expectedPageSize,
                "--force"
            ],
            args);
    }

    [Theory]
    [InlineData("wia", "wia")]
    [InlineData("escl", "escl")]
    [InlineData("twain", "twain")]
    [InlineData("invalid", "wia")]
    public void BuildListDevicesArguments_NormalizesDriver(string input, string expectedDriver)
    {
        var args = Naps2ScannerBridgeClient.BuildListDevicesArguments(input);
        Assert.Equal(["--listdevices", "--driver", expectedDriver], args);
    }

    [Fact]
    public void FormatErrorMessage_UsesStdErrOrStdOut_RedactsPaths_AndCapsLength()
    {
        var fromStdErr = Naps2ScannerBridgeClient.FormatErrorMessage(
            1,
            @"No scanned pages. File C:\Temp\secret.pdf not created.",
            "ignored stdout");
        Assert.Contains("No scanned pages.", fromStdErr);
        Assert.Contains("[path]", fromStdErr);
        Assert.DoesNotContain(@"C:\Temp\secret.pdf", fromStdErr);
        Assert.DoesNotContain("ignored stdout", fromStdErr);

        var fromStdOut = Naps2ScannerBridgeClient.FormatErrorMessage(1, "   ", "Device busy");
        Assert.Equal("NAPS2 scan failed (exit code 1): Device busy", fromStdOut);

        var longMessage = Naps2ScannerBridgeClient.FormatErrorMessage(1, new string('x', 300), null);
        Assert.EndsWith("…", longMessage);
        Assert.True(longMessage.Length <= "NAPS2 scan failed (exit code 1): ".Length + Naps2ScannerBridgeClient.MaxErrorDetailLength);

        var fallback = Naps2ScannerBridgeClient.FormatErrorMessage(1, null, null);
        Assert.Equal("NAPS2 scan failed (exit code 1). Check scanner power, connection, and DeviceName.", fallback);
    }

    [Fact]
    public async Task ReadAndValidateOutputAsync_RejectsEmptyAndOversized_AndAcceptsValidPdf()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"naps2-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var emptyPath = Path.Combine(tempDir, "empty.pdf");
            await File.WriteAllBytesAsync(emptyPath, []);
            var emptyResult = await Naps2ScannerBridgeClient.ReadAndValidateOutputAsync(emptyPath, "empty.pdf");
            Assert.False(emptyResult.Success);

            var oversizedPath = Path.Combine(tempDir, "oversized.pdf");
            using (var fs = new FileStream(oversizedPath, FileMode.CreateNew, FileAccess.Write))
            {
                fs.SetLength(DocIntelFileValidator.MaxUploadBytes + 1);
            }
            var oversizedResult = await Naps2ScannerBridgeClient.ReadAndValidateOutputAsync(oversizedPath, "oversized.pdf");
            Assert.False(oversizedResult.Success);

            var validPath = Path.Combine(tempDir, "valid.pdf");
            byte[] pdfBytes = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34];
            await File.WriteAllBytesAsync(validPath, pdfBytes);
            var validResult = await Naps2ScannerBridgeClient.ReadAndValidateOutputAsync(validPath, "valid.pdf");
            Assert.True(validResult.Success);
            Assert.Equal("application/pdf", validResult.ContentType);
            Assert.Equal(pdfBytes, validResult.Content);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
