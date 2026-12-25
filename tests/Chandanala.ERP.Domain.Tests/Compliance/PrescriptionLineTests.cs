using Chandanala.ERP.Domain.Compliance.Entities;

namespace Chandanala.ERP.Domain.Tests.Compliance;

public sealed class PrescriptionLineTests
{
    [Fact]
    public void RecordDispense_PartialAndFullDispense_UpdatesRemainingQuantity()
    {
        var line = PrescriptionLine.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Amoxicillin 500mg",
            quantityPrescribed: 10m,
            strengthSnapshot: "500mg");

        Assert.Equal(10m, line.RemainingQuantity);

        line.RecordDispense(4m);
        Assert.Equal(4m, line.QuantityDispensed);
        Assert.Equal(6m, line.RemainingQuantity);

        line.RecordDispense(6m);
        Assert.Equal(10m, line.QuantityDispensed);
        Assert.Equal(0m, line.RemainingQuantity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RecordDispense_ZeroOrNegativeQuantity_ThrowsArgumentOutOfRangeException(decimal qty)
    {
        var line = PrescriptionLine.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Azithromycin 500mg",
            quantityPrescribed: 5m);

        Assert.Throws<ArgumentOutOfRangeException>(() => line.RecordDispense(qty));
        Assert.Equal(0m, line.QuantityDispensed);
    }

    [Fact]
    public void RecordDispense_OverDispense_ThrowsInvalidOperationException()
    {
        var line = PrescriptionLine.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Alprazolam 0.5mg",
            quantityPrescribed: 10m);

        line.RecordDispense(7m);

        Assert.Throws<InvalidOperationException>(() => line.RecordDispense(4m));
        Assert.Equal(7m, line.QuantityDispensed);
        Assert.Equal(3m, line.RemainingQuantity);
    }
}
