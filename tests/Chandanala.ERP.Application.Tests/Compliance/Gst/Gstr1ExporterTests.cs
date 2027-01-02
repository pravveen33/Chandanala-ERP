using System.Text;
using Chandanala.ERP.Application.Compliance.Gst;

namespace Chandanala.ERP.Application.Tests.Compliance.Gst;

public sealed class Gstr1ExporterTests
{
    private readonly Gstr1Exporter _exporter = new();

    [Fact]
    public void AllExports_CsvAndJson_AreUtf8WithoutBom_AndDeterministic()
    {
        var snapshot = BuildSampleSnapshot();

        var artifactsFirst = new[]
        {
            _exporter.ExportTable4B2B(snapshot, Gstr1ExportFormat.Csv),
            _exporter.ExportTable4B2B(snapshot, Gstr1ExportFormat.Json),
            _exporter.ExportTable7B2CSmall(snapshot, Gstr1ExportFormat.Csv),
            _exporter.ExportTable7B2CSmall(snapshot, Gstr1ExportFormat.Json),
            _exporter.ExportTable12Hsn(snapshot, Gstr1ExportFormat.Csv),
            _exporter.ExportTable12Hsn(snapshot, Gstr1ExportFormat.Json),
            _exporter.ExportTable13DocumentsIssued(snapshot, Gstr1ExportFormat.Csv),
            _exporter.ExportTable13DocumentsIssued(snapshot, Gstr1ExportFormat.Json)
        };

        var artifactsSecond = new[]
        {
            _exporter.ExportTable4B2B(snapshot, Gstr1ExportFormat.Csv),
            _exporter.ExportTable4B2B(snapshot, Gstr1ExportFormat.Json),
            _exporter.ExportTable7B2CSmall(snapshot, Gstr1ExportFormat.Csv),
            _exporter.ExportTable7B2CSmall(snapshot, Gstr1ExportFormat.Json),
            _exporter.ExportTable12Hsn(snapshot, Gstr1ExportFormat.Csv),
            _exporter.ExportTable12Hsn(snapshot, Gstr1ExportFormat.Json),
            _exporter.ExportTable13DocumentsIssued(snapshot, Gstr1ExportFormat.Csv),
            _exporter.ExportTable13DocumentsIssued(snapshot, Gstr1ExportFormat.Json)
        };

        for (var i = 0; i < artifactsFirst.Length; i++)
        {
            var bytes = artifactsFirst[i].Content;
            Assert.NotEmpty(bytes);

            var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            Assert.False(hasBom, $"Artifact '{artifactsFirst[i].FileName}' must not contain a UTF-8 BOM.");
            Assert.Equal(bytes, artifactsSecond[i].Content);
        }
    }

    [Fact]
    public void ExportTable4B2B_RoundsAwayFromZero_AndEscapesCsvCommasAndQuotes()
    {
        var snapshot = new Gstr1ReturnSnapshot(
            Year: 2026,
            Month: 12,
            Table4B2B:
            [
                new Gstr1Table4B2BRow(
                    InvoiceNumber: "INV,\"2026-02\"",
                    InvoiceDate: new DateOnly(2026, 12, 31),
                    CustomerGstin: "36AAACC1234F1Z5",
                    PlaceOfSupply: "36",
                    IsInterState: false,
                    TaxableValue: 100.005m,
                    CgstAmount: 2.505m,
                    SgstAmount: 2.505m,
                    IgstAmount: 0m,
                    CessAmount: 0m,
                    InvoiceValue: 105.015m)
            ],
            Table7B2CSmall: [],
            Table12Hsn: [],
            Table13DocumentsIssued: []);

        var artifact = _exporter.ExportTable4B2B(snapshot, Gstr1ExportFormat.Csv);
        var csv = Encoding.UTF8.GetString(artifact.Content);

        Assert.Contains("\"INV,\"\"2026-02\"\"\"", csv);
        Assert.Contains("100.01,2.51,2.51,0.00,0.00,105.02", csv);
    }

    [Fact]
    public void ExportTable13DocumentsIssued_ReportsTotalCancelledAndNetIssued()
    {
        var snapshot = new Gstr1ReturnSnapshot(
            Year: 2026,
            Month: 12,
            Table4B2B: [],
            Table7B2CSmall: [],
            Table12Hsn: [],
            Table13DocumentsIssued:
            [
                new Gstr1Table13DocIssuedRow(
                    DocumentType: "Invoices for outward supply",
                    SerialFrom: "INV-20261201-0001",
                    SerialTo: "INV-20261231-0010",
                    TotalIssued: 10,
                    CancelledCount: 2,
                    NetIssued: 8)
            ]);

        var artifact = _exporter.ExportTable13DocumentsIssued(snapshot, Gstr1ExportFormat.Csv);
        var csv = Encoding.UTF8.GetString(artifact.Content);

        Assert.Contains("Invoices for outward supply,INV-20261201-0001,INV-20261231-0010,10,2,8", csv);
    }

    private static Gstr1ReturnSnapshot BuildSampleSnapshot() =>
        new(
            Year: 2026,
            Month: 12,
            Table4B2B:
            [
                new Gstr1Table4B2BRow("INV-002", new DateOnly(2026, 12, 10), "36AAACC1234F1Z5", "36", false, 500m, 12.50m, 12.50m, 0m, 0m, 525m),
                new Gstr1Table4B2BRow("INV-001", new DateOnly(2026, 12, 5), "36AAACC1234F1Z5", "36", false, 100m, 2.50m, 2.50m, 0m, 0m, 105m)
            ],
            Table7B2CSmall:
            [
                new Gstr1Table7B2CSmallRow("RETAIL", "36", 12m, 200m, 12m, 12m, 0m, 0m)
            ],
            Table12Hsn:
            [
                new Gstr1Table12HsnRow("30049099", "STR", 12m, 10m, 200m, 12m, 12m, 0m, 0m, 224m)
            ],
            Table13DocumentsIssued:
            [
                new Gstr1Table13DocIssuedRow("Invoices for outward supply", "INV-001", "INV-003", 3, 1, 2)
            ]);
}
