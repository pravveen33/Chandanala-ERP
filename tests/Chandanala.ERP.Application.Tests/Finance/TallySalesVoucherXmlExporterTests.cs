using System.Globalization;
using System.Xml.Linq;
using Chandanala.ERP.Application;
using Chandanala.ERP.Application.Finance.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Chandanala.ERP.Application.Tests.Finance;

public sealed class TallySalesVoucherXmlExporterTests
{
    private readonly TallySalesVoucherXmlExporter _exporter = new();

    [Fact]
    public void ExportToXml_IntraStateWithPositiveRoundOff_EmitsCgstSgstRoundOffAndBalancesToZero()
    {
        var request = new TallySalesVoucherExportRequest(
            CompanyName: "Shaarada Medical Stores",
            Vouchers:
            [
                new TallySalesVoucherExportItem(
                    InvoiceNumber: "SINV-0001-2026/27",
                    InvoiceDate: new DateOnly(2026, 12, 31),
                    PartyLedgerName: "Sri Balaji Pharma Distributors",
                    TaxableAmount: 1838.63m,
                    CgstAmount: 45.97m,
                    SgstAmount: 45.97m,
                    IgstAmount: 0m,
                    RoundOff: 0.43m,
                    GrandTotal: 1931.00m,
                    IsInterState: false,
                    Narration: "Wholesale credit sale",
                    PartyGstin: "36ABCDE1234F1Z5")
            ]);

        var bytes = _exporter.ExportToUtf8Bytes(request);
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);

        var xml = _exporter.ExportToXml(request);
        var doc = XDocument.Parse(xml);
        var entries = doc.Descendants("ALLLEDGERENTRIES.LIST").ToList();

        Assert.Equal(5, entries.Count);
        Assert.Contains(entries, e => e.Element("LEDGERNAME")?.Value == "Output CGST" && e.Element("AMOUNT")?.Value == "45.97");
        Assert.Contains(entries, e => e.Element("LEDGERNAME")?.Value == "Output SGST" && e.Element("AMOUNT")?.Value == "45.97");
        Assert.Contains(entries, e => e.Element("LEDGERNAME")?.Value == "Round Off" && e.Element("AMOUNT")?.Value == "0.43");
        Assert.DoesNotContain(entries, e => e.Element("LEDGERNAME")?.Value == "Output IGST");

        var netSum = entries.Sum(e => decimal.Parse(e.Element("AMOUNT")!.Value, CultureInfo.InvariantCulture));
        Assert.Equal(0.00m, netSum);
    }

    [Fact]
    public void ExportToXml_InterStateWithNegativeRoundOff_EmitsIgstAndDebitRoundOff()
    {
        var request = new TallySalesVoucherExportRequest(
            CompanyName: "Shaarada Medical Stores",
            Vouchers:
            [
                new TallySalesVoucherExportItem(
                    InvoiceNumber: "SINV-0002-2026/27",
                    InvoiceDate: new DateOnly(2027, 1, 1),
                    PartyLedgerName: "Andhra Medico Agencies",
                    TaxableAmount: 1000.00m,
                    CgstAmount: 0m,
                    SgstAmount: 0m,
                    IgstAmount: 120.40m,
                    RoundOff: -0.40m,
                    GrandTotal: 1120.00m,
                    IsInterState: true)
            ]);

        var xml = _exporter.ExportToXml(request);
        var doc = XDocument.Parse(xml);
        var entries = doc.Descendants("ALLLEDGERENTRIES.LIST").ToList();

        Assert.Equal(4, entries.Count);
        Assert.Contains(entries, e => e.Element("LEDGERNAME")?.Value == "Output IGST" && e.Element("AMOUNT")?.Value == "120.40");
        Assert.Contains(entries, e =>
            e.Element("LEDGERNAME")?.Value == "Round Off" &&
            e.Element("ISDEEMEDPOSITIVE")?.Value == "Yes" &&
            e.Element("AMOUNT")?.Value == "-0.40");
        Assert.DoesNotContain(entries, e => e.Element("LEDGERNAME")?.Value == "Output CGST");
        Assert.DoesNotContain(entries, e => e.Element("LEDGERNAME")?.Value == "Output SGST");

        var netSum = entries.Sum(e => decimal.Parse(e.Element("AMOUNT")!.Value, CultureInfo.InvariantCulture));
        Assert.Equal(0.00m, netSum);
    }

    [Fact]
    public void ExportToXml_UnbalancedTotals_ThrowsInvalidOperationException()
    {
        var request = new TallySalesVoucherExportRequest(
            CompanyName: "Shaarada Medical Stores",
            Vouchers:
            [
                new TallySalesVoucherExportItem(
                    InvoiceNumber: "SINV-BAD-01",
                    InvoiceDate: new DateOnly(2027, 1, 1),
                    PartyLedgerName: "Party A",
                    TaxableAmount: 100m,
                    CgstAmount: 6m,
                    SgstAmount: 6m,
                    IgstAmount: 0m,
                    RoundOff: 0m,
                    GrandTotal: 120m,
                    IsInterState: false)
            ]);

        var ex = Assert.Throws<InvalidOperationException>(() => _exporter.ExportToXml(request));
        Assert.Contains("unbalanced", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ExportToXml_MixedInterStateAndCgst_ThrowsInvalidOperationException()
    {
        var request = new TallySalesVoucherExportRequest(
            CompanyName: "Shaarada Medical Stores",
            Vouchers:
            [
                new TallySalesVoucherExportItem(
                    InvoiceNumber: "SINV-BAD-02",
                    InvoiceDate: new DateOnly(2027, 1, 1),
                    PartyLedgerName: "Party B",
                    TaxableAmount: 100m,
                    CgstAmount: 6m,
                    SgstAmount: 0m,
                    IgstAmount: 6m,
                    RoundOff: 0m,
                    GrandTotal: 112m,
                    IsInterState: true)
            ]);

        Assert.Throws<InvalidOperationException>(() => _exporter.ExportToXml(request));
    }

    [Fact]
    public void AddApplication_RegistersTallySalesVoucherXmlExporterAsScoped()
    {
        var services = new ServiceCollection();
        services.AddApplication();

        var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(ITallySalesVoucherXmlExporter));

        Assert.NotNull(descriptor);
        Assert.Equal(typeof(TallySalesVoucherXmlExporter), descriptor!.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }
}
