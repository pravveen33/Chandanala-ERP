using Chandanala.ERP.Application.Medicines.Services;
using Chandanala.ERP.Domain.Medicines.Entities;
using Xunit;

namespace Chandanala.ERP.Application.Tests.Medicines;

public sealed class ProductCodeAndDuplicateTests
{
    [Fact]
    public void ProductCodeSequence_FormatsSequentialCodesWithSixDigitPadding()
    {
        var sequence = ProductCodeSequence.Create();

        var first = sequence.AllocateNext();
        var second = sequence.AllocateNext();

        Assert.Equal("MED-000001", first);
        Assert.Equal("MED-000002", second);
        Assert.Equal(3, sequence.NextNumber);
    }

    [Fact]
    public void FormatProductCode_TrimsAndUppercasesPrefix()
    {
        var code = ProductCodeSequence.FormatProductCode(" med ", 42);

        Assert.Equal("MED-000042", code);
    }

    [Fact]
    public void Detect_MatchesCompositeKeyCaseAndWhitespaceNormalized()
    {
        var manufacturerId = Guid.NewGuid();
        var dosageFormId = Guid.NewGuid();
        var packSizeId = Guid.NewGuid();

        var existing = new[]
        {
            new MedicineDuplicateCandidate(
                Id: Guid.NewGuid(),
                MedicineCode: "MED-000001",
                BrandName: "Dolo 650",
                Barcode: "8901234567890",
                ManufacturerId: manufacturerId,
                Strength: "650 mg",
                DosageFormId: dosageFormId,
                PackSizeId: packSizeId)
        };

        var candidate = new MedicineDuplicateCandidate(
            Id: Guid.Empty,
            MedicineCode: "",
            BrandName: "  dolo   650 ",
            Barcode: "",
            ManufacturerId: manufacturerId,
            Strength: "650   MG",
            DosageFormId: dosageFormId,
            PackSizeId: packSizeId);

        var result = MedicineDuplicateDetector.Detect(candidate, existing);

        Assert.False(result.HasHardBlock);
        Assert.True(result.HasWarnings);
        Assert.Single(result.CompositeMatches);
        Assert.Equal("MED-000001", result.CompositeMatches[0].MedicineCode);
    }

    [Fact]
    public void Detect_IgnoresNonMatchingStrengthOrPackSize()
    {
        var manufacturerId = Guid.NewGuid();
        var dosageFormId = Guid.NewGuid();
        var packSize10 = Guid.NewGuid();
        var packSize15 = Guid.NewGuid();

        var existing = new[]
        {
            new MedicineDuplicateCandidate(
                Id: Guid.NewGuid(),
                MedicineCode: "MED-000001",
                BrandName: "Dolo",
                Barcode: "",
                ManufacturerId: manufacturerId,
                Strength: "500 mg",
                DosageFormId: dosageFormId,
                PackSizeId: packSize10)
        };

        var differentStrength = new MedicineDuplicateCandidate(
            Guid.Empty, "", "Dolo", "", manufacturerId, "650 mg", dosageFormId, packSize10);
        var differentPackSize = new MedicineDuplicateCandidate(
            Guid.Empty, "", "Dolo", "", manufacturerId, "500 mg", dosageFormId, packSize15);

        Assert.False(MedicineDuplicateDetector.Detect(differentStrength, existing).HasWarnings);
        Assert.False(MedicineDuplicateDetector.Detect(differentPackSize, existing).HasWarnings);
    }

    [Fact]
    public void Detect_FlagsExactNonEmptyBarcodeAsHardBlock()
    {
        var existing = new[]
        {
            new MedicineDuplicateCandidate(
                Id: Guid.NewGuid(),
                MedicineCode: "MED-000009",
                BrandName: "Existing Brand",
                Barcode: "8901234567890",
                ManufacturerId: Guid.NewGuid(),
                Strength: "100 mg",
                DosageFormId: Guid.NewGuid(),
                PackSizeId: Guid.NewGuid())
        };

        var candidate = new MedicineDuplicateCandidate(
            Guid.Empty, "", "Different Brand", "  8901234567890 ",
            Guid.NewGuid(), "200 mg", Guid.NewGuid(), Guid.NewGuid());

        var result = MedicineDuplicateDetector.Detect(candidate, existing);

        Assert.True(result.HasHardBlock);
        Assert.Equal("MED-000009", result.BarcodeMatch!.MedicineCode);
        Assert.False(result.HasWarnings);
    }
}
