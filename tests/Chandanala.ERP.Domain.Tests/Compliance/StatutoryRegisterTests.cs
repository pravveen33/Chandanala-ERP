using Chandanala.ERP.Domain.Compliance.Entities;

namespace Chandanala.ERP.Domain.Tests.Compliance;

public sealed class StatutoryRegisterTests
{
    [Fact]
    public void ScheduleH1RegisterEntry_Create_SetsDefaultThreeYearRetention()
    {
        var recordedAt = new DateTimeOffset(2026, 7, 15, 10, 30, 0, TimeSpan.Zero);

        var entry = ScheduleH1RegisterEntry.Create(
            entryNumber: "H1-2026-0001",
            recordedAtUtc: recordedAt,
            saleId: Guid.NewGuid(),
            invoiceNumber: "INV-2026-0001",
            prescriptionId: Guid.NewGuid(),
            prescriptionNumber: "RX-2026-0001",
            patientName: "Asha Devi",
            prescriberName: "Dr. R. Sen",
            medicineId: Guid.NewGuid(),
            medicineNameSnapshot: "Azithromycin 500mg",
            batchId: Guid.NewGuid(),
            batchNumber: "B-101",
            quantityDispensed: 5m,
            dispensedByPharmacistId: Guid.NewGuid(),
            dispensedByPharmacistName: "S. Roy");

        Assert.Equal(new DateOnly(2029, 7, 15), entry.RetentionUntilDate);
        Assert.Equal(5m, entry.QuantityDispensed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void ScheduleH1RegisterEntry_Create_WhenQuantityNotPositive_Throws(decimal quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ScheduleH1RegisterEntry.Create(
                entryNumber: "H1-2026-0002",
                recordedAtUtc: DateTimeOffset.UtcNow,
                saleId: Guid.NewGuid(),
                invoiceNumber: "INV-2026-0002",
                prescriptionId: Guid.NewGuid(),
                prescriptionNumber: "RX-2026-0002",
                patientName: "Asha Devi",
                prescriberName: "Dr. R. Sen",
                medicineId: Guid.NewGuid(),
                medicineNameSnapshot: "Azithromycin 500mg",
                batchId: Guid.NewGuid(),
                batchNumber: "B-101",
                quantityDispensed: quantity,
                dispensedByPharmacistId: Guid.NewGuid(),
                dispensedByPharmacistName: "S. Roy"));
    }

    [Fact]
    public void ScheduleXRecordEntry_Create_SetsDefaultTwoYearRetention()
    {
        var recordedAt = new DateTimeOffset(2026, 7, 15, 10, 30, 0, TimeSpan.Zero);

        var entry = ScheduleXRecordEntry.Create(
            entryNumber: "X-2026-0001",
            recordedAtUtc: recordedAt,
            saleId: Guid.NewGuid(),
            invoiceNumber: "INV-2026-0003",
            prescriptionId: Guid.NewGuid(),
            prescriptionNumber: "RX-2026-0003",
            patientName: "Ramesh Kumar",
            prescriberName: "Dr. M. Das",
            medicineId: Guid.NewGuid(),
            medicineNameSnapshot: "Alprazolam 0.5mg",
            batchId: Guid.NewGuid(),
            batchNumber: "BX-201",
            quantityDispensed: 10m,
            duplicateCopyReference: "docintel://rx-copies/2026/rx-0003.pdf",
            dispensedByPharmacistId: Guid.NewGuid(),
            dispensedByPharmacistName: "S. Roy");

        Assert.Equal(new DateOnly(2028, 7, 15), entry.RetentionUntilDate);
        Assert.Equal("docintel://rx-copies/2026/rx-0003.pdf", entry.DuplicateCopyReference);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ScheduleXRecordEntry_Create_WhenDuplicateCopyReferenceMissing_Throws(string duplicateRef)
    {
        Assert.Throws<ArgumentException>(() =>
            ScheduleXRecordEntry.Create(
                entryNumber: "X-2026-0002",
                recordedAtUtc: DateTimeOffset.UtcNow,
                saleId: Guid.NewGuid(),
                invoiceNumber: "INV-2026-0004",
                prescriptionId: Guid.NewGuid(),
                prescriptionNumber: "RX-2026-0004",
                patientName: "Ramesh Kumar",
                prescriberName: "Dr. M. Das",
                medicineId: Guid.NewGuid(),
                medicineNameSnapshot: "Alprazolam 0.5mg",
                batchId: Guid.NewGuid(),
                batchNumber: "BX-201",
                quantityDispensed: 10m,
                duplicateCopyReference: duplicateRef,
                dispensedByPharmacistId: Guid.NewGuid(),
                dispensedByPharmacistName: "S. Roy"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ScheduleXRecordEntry_Create_WhenQuantityNotPositive_Throws(decimal quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ScheduleXRecordEntry.Create(
                entryNumber: "X-2026-0003",
                recordedAtUtc: DateTimeOffset.UtcNow,
                saleId: Guid.NewGuid(),
                invoiceNumber: "INV-2026-0005",
                prescriptionId: Guid.NewGuid(),
                prescriptionNumber: "RX-2026-0005",
                patientName: "Ramesh Kumar",
                prescriberName: "Dr. M. Das",
                medicineId: Guid.NewGuid(),
                medicineNameSnapshot: "Alprazolam 0.5mg",
                batchId: Guid.NewGuid(),
                batchNumber: "BX-201",
                quantityDispensed: quantity,
                duplicateCopyReference: "docintel://rx-copies/2026/rx-0005.pdf",
                dispensedByPharmacistId: Guid.NewGuid(),
                dispensedByPharmacistName: "S. Roy"));
    }
}
