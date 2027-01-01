using Chandanala.ERP.Application.Core.Printing;
using Chandanala.ERP.Web.Services.Printing;
using Xunit;

namespace Chandanala.ERP.Web.Tests.Printing;

public sealed class SystemPrinterDiscoveryTests
{
    [Fact]
    public void ParsePrintersJson_HandlesArrayDeduplicatesAndOrdersDefaultFirst()
    {
        const string json = """
            [
                {"Name":"Microsoft Print to PDF","Default":false,"Network":false,"PortName":"PORTPROMPT:","DriverName":"Microsoft Print To PDF"},
                {"Name":"EPSON L3250 Series","Default":true,"Network":false,"PortName":"USB001","DriverName":"EPSON L3250 Series"},
                {"Name":"EPSON L3250 Series","Default":true,"Network":false,"PortName":"USB001","DriverName":"EPSON L3250 Series"}
            ]
            """;

        var printers = WindowsSystemPrinterDiscoveryService.ParsePrintersJson(json);

        Assert.Equal(2, printers.Count);
        Assert.Equal("EPSON L3250 Series", printers[0].Name);
        Assert.True(printers[0].IsDefault);
        Assert.Equal("USB001", printers[0].PortName);
        Assert.Equal("Microsoft Print to PDF", printers[1].Name);
        Assert.False(printers[1].IsDefault);
    }

    [Fact]
    public void ParsePrintersJson_HandlesSingleObjectAndInvalidInput()
    {
        const string singleJson = """{"Name":"EPSON L3250 Series","Default":true,"Network":true,"PortName":"IP_192.168.1.50","DriverName":"EPSON"}""";
        var single = WindowsSystemPrinterDiscoveryService.ParsePrintersJson(singleJson);
        Assert.Single(single);
        Assert.True(single[0].IsDefault);
        Assert.True(single[0].IsNetwork);

        Assert.Empty(WindowsSystemPrinterDiscoveryService.ParsePrintersJson(null));
        Assert.Empty(WindowsSystemPrinterDiscoveryService.ParsePrintersJson("   "));
        Assert.Empty(WindowsSystemPrinterDiscoveryService.ParsePrintersJson("not-json"));
    }

    [Fact]
    public void ResolveDefaultPrinter_PrefersOverrideThenOsDefaultThenFirst()
    {
        IReadOnlyList<SystemPrinterInfo> printers =
        [
            new("Printer A", IsDefault: false, IsNetwork: false, "USB001", "DrvA", false),
            new("EPSON L3250 Series", IsDefault: true, IsNetwork: false, "USB002", "EpsonDrv", false)
        ];

        var overrideMatch = WindowsSystemPrinterDiscoveryService.ResolveDefaultPrinter(printers, "Printer A");
        Assert.Equal("Printer A", overrideMatch?.Name);

        var osDefault = WindowsSystemPrinterDiscoveryService.ResolveDefaultPrinter(printers, "Missing Printer");
        Assert.Equal("EPSON L3250 Series", osDefault?.Name);

        var noDefaultList = new List<SystemPrinterInfo>
        {
            new("Only Printer", IsDefault: false, IsNetwork: false, "USB001", "Drv", false)
        };
        Assert.Equal("Only Printer", WindowsSystemPrinterDiscoveryService.ResolveDefaultPrinter(noDefaultList)?.Name);
        Assert.Null(WindowsSystemPrinterDiscoveryService.ResolveDefaultPrinter([]));
    }

    [Fact]
    public void SystemPrintPreferences_HaveExpectedDefaults()
    {
        var prefs = new SystemPrintPreferences();
        Assert.Null(prefs.PrinterName);
        Assert.Equal("A4", prefs.PaperSize);
        Assert.Equal("Portrait", prefs.Orientation);
        Assert.Equal("Color", prefs.ColorMode);
        Assert.Equal(1, prefs.Copies);
        Assert.Equal("None", prefs.Duplex);
    }
}
