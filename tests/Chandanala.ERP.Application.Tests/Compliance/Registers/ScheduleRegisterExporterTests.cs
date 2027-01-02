using System.Text;
using Chandanala.ERP.Application.Compliance.Registers;

namespace Chandanala.ERP.Application.Tests.Compliance.Registers;

public sealed class ScheduleRegisterExporterTests
{
    private readonly ScheduleRegisterExporter _exporter = new();

    [Fact]
    public void Export_CsvAndJson_AreUtf8WithoutBom_Deterministic_AndSortedByRecordedAtThenEntryNumber()
    {
        var t1 = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
        var t2 = new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);
        var rows = new[]
        {
            BuildRow("H1", "H1-002", t2, "INV-2", "B-2", "Patient Two", "Dr. B", "Med B"),
            BuildRow("X", "X-001", t1, "INV-1", "B-1", "Patient One", "Dr. A", "Med A"),
            BuildRow("H1", "H1-001", t1, "INV-1", "B-1", "Patient Zero", "Dr. A", "Med A")
        };

        var filter = new ScheduleRegisterFilterRequest(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

        var csv1 = _exporter.Export(rows, filter, ScheduleRegisterExportFormat.Csv);
        var csv2 = _exporter.Export(rows, filter, ScheduleRegisterExportFormat.Csv);
        var json1 = _exporter.Export(rows, filter, ScheduleRegisterExportFormat.Json);
        var json2 = _exporter.Export(rows, filter, ScheduleRegisterExportFormat.Json);

        AssertNoBom(csv1.Content);
        AssertNoBom(json1.Content);
        Assert.Equal(csv1.Content, csv2.Content);
        Assert.Equal(json1.Content, json2.Content);

        var sorted = _exporter.FilterAndSort(rows, filter);
        Assert.Equal(["H1-001", "X-001", "H1-002"], sorted.Select(r => r.EntryNumber).ToArray());
    }

    [Fact]
    public void ExportCsv_HandlesNullOptionalFieldsWithoutLiteralNull_AndEscapesCommasAndQuotes()
    {
        var row = new ScheduleRegisterEntryRow(
            TenantId: Guid.NewGuid(),
            ScheduleClass: "H1",
            EntryNumber: "H1-010",
            RecordedAtUtc: new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero),
            SaleId: Guid.NewGuid(),
            InvoiceNumber: "INV-010",
            PrescriptionId: Guid.NewGuid(),
            PrescriptionNumber: "RX-010",
            PatientName: "Rao, \"Kiran\"",
            PatientAddress: null,
            PrescriberName: "Dr. Sharma",
            PrescriberRegistrationNumber: null,
            MedicineId: Guid.NewGuid(),
            MedicineNameSnapshot: "Cefixime 200mg, \"Tab\"",
            BatchId: Guid.NewGuid(),
            BatchNumber: "B-H1",
            ExpiryDate: null,
            QuantityDispensed: 10m,
            DispensedByPharmacistId: Guid.NewGuid(),
            DispensedByPharmacistName: "Pharmacist One",
            RetentionUntilDate: new DateOnly(2029, 12, 15));

        var filter = new ScheduleRegisterFilterRequest(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));
        var artifact = _exporter.Export([row], filter, ScheduleRegisterExportFormat.Csv);
        var csv = Encoding.UTF8.GetString(artifact.Content);

        Assert.Contains("\"Rao, \"\"Kiran\"\"\"", csv);
        Assert.Contains("\"Cefixime 200mg, \"\"Tab\"\"\"", csv);
        Assert.DoesNotContain(",null,", csv, StringComparison.OrdinalIgnoreCase);

        var jsonArtifact = _exporter.Export([row], filter, ScheduleRegisterExportFormat.Json);
        var json = Encoding.UTF8.GetString(jsonArtifact.Content);
        Assert.Contains("\"prescriber_registration_number\": null", json);
        Assert.Contains("\"patient_address\": null", json);
        Assert.Contains("\"expiry_date\": null", json);
    }

    [Fact]
    public void FilterAndSort_FiltersByScheduleClassDateRangeBatchAndInvoice()
    {
        var rows = new[]
        {
            BuildRow("H1", "H1-001", new DateTimeOffset(2026, 11, 30, 23, 59, 0, TimeSpan.Zero), "INV-100", "B-OLD", "Old", "Dr. A", "Med A"),
            BuildRow("H1", "H1-002", new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero), "INV-200", "B-123", "Mid", "Dr. B", "Med B"),
            BuildRow("X", "X-001", new DateTimeOffset(2026, 12, 12, 8, 0, 0, TimeSpan.Zero), "INV-201", "B-123", "Ctrl", "Dr. C", "Med C")
        };

        var decFilter = new ScheduleRegisterFilterRequest(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));
        Assert.Equal(["H1-002", "X-001"], _exporter.FilterAndSort(rows, decFilter).Select(r => r.EntryNumber).ToArray());

        var h1Only = decFilter with { ScheduleClass = "H1" };
        Assert.Equal(["H1-002"], _exporter.FilterAndSort(rows, h1Only).Select(r => r.EntryNumber).ToArray());

        var xOnly = decFilter with { ScheduleClass = "X" };
        Assert.Equal(["X-001"], _exporter.FilterAndSort(rows, xOnly).Select(r => r.EntryNumber).ToArray());

        var byBatch = decFilter with { BatchNumber = "B-123" };
        Assert.Equal(2, _exporter.FilterAndSort(rows, byBatch).Count);

        var byInvoice = decFilter with { InvoiceNumber = "INV-201" };
        Assert.Equal(["X-001"], _exporter.FilterAndSort(rows, byInvoice).Select(r => r.EntryNumber).ToArray());
    }

    private static void AssertNoBom(byte[] bytes)
    {
        Assert.NotEmpty(bytes);
        var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        Assert.False(hasBom, "Export artifact must not contain a UTF-8 BOM.");
    }

    private static ScheduleRegisterEntryRow BuildRow(
        string scheduleClass,
        string entryNumber,
        DateTimeOffset recordedAtUtc,
        string invoiceNumber,
        string batchNumber,
        string patientName,
        string prescriberName,
        string medicineName) =>
        new(
            TenantId: Guid.NewGuid(),
            ScheduleClass: scheduleClass,
            EntryNumber: entryNumber,
            RecordedAtUtc: recordedAtUtc,
            SaleId: Guid.NewGuid(),
            InvoiceNumber: invoiceNumber,
            PrescriptionId: Guid.NewGuid(),
            PrescriptionNumber: $"RX-{entryNumber}",
            PatientName: patientName,
            PatientAddress: "Warangal",
            PrescriberName: prescriberName,
            PrescriberRegistrationNumber: null,
            MedicineId: Guid.NewGuid(),
            MedicineNameSnapshot: medicineName,
            BatchId: Guid.NewGuid(),
            BatchNumber: batchNumber,
            ExpiryDate: new DateOnly(2028, 12, 31),
            QuantityDispensed: 5m,
            DispensedByPharmacistId: Guid.NewGuid(),
            DispensedByPharmacistName: "Pharmacist",
            RetentionUntilDate: new DateOnly(2029, 12, 31));
}
