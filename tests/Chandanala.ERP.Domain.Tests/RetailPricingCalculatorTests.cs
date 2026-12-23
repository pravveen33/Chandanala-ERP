using Chandanala.ERP.Domain.Operations.Services;

namespace Chandanala.ERP.Domain.Tests;

public sealed class RetailPricingCalculatorTests
{
    [Theory]
    [InlineData(100, 10, 10.0000)]
    [InlineData(125, 15, 8.3333)]
    [InlineData(0, 10, 0.0000)]
    public void CalculateUnitPriceFromPack_ReturnsFourDecimalRoundedUnitPrice(
        decimal packPrice,
        decimal unitsPerPack,
        decimal expectedUnitPrice)
    {
        var actual = RetailPricingCalculator.CalculateUnitPriceFromPack(packPrice, unitsPerPack);

        Assert.Equal(expectedUnitPrice, actual);
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(100, 0)]
    [InlineData(100, -5)]
    public void CalculateUnitPriceFromPack_InvalidInputs_ThrowsArgumentOutOfRangeException(
        decimal packPrice,
        decimal unitsPerPack)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RetailPricingCalculator.CalculateUnitPriceFromPack(packPrice, unitsPerPack));
    }

    [Theory]
    [InlineData(0, 10, 0)]
    [InlineData(3, 10, 30)]
    [InlineData(2, 15, 30)]
    public void ConvertPacksToUnits_ValidWholeResult_ReturnsTotalUnits(
        int packCount,
        decimal unitsPerPack,
        int expectedUnits)
    {
        var actual = RetailPricingCalculator.ConvertPacksToUnits(packCount, unitsPerPack);

        Assert.Equal(expectedUnits, actual);
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(2, 0)]
    [InlineData(2, -10)]
    [InlineData(int.MaxValue, 2)]
    public void ConvertPacksToUnits_OutOfRangeInputs_ThrowsArgumentOutOfRangeException(
        int packCount,
        decimal unitsPerPack)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RetailPricingCalculator.ConvertPacksToUnits(packCount, unitsPerPack));
    }

    [Fact]
    public void ConvertPacksToUnits_FractionalTotalUnits_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() =>
            RetailPricingCalculator.ConvertPacksToUnits(1, 2.5m));
    }

    [Theory]
    [InlineData(100, 0, 100.00, 0.00)]
    [InlineData(105, 5, 100.00, 5.00)]
    [InlineData(112, 12, 100.00, 12.00)]
    [InlineData(118, 18, 100.00, 18.00)]
    [InlineData(100, 12, 89.29, 10.71)]
    [InlineData(99.99, 18, 84.74, 15.25)]
    public void ExtractInclusiveGst_PreservesTotalWithZeroRoundingDrift(
        decimal inclusiveAmount,
        decimal gstPercent,
        decimal expectedTaxable,
        decimal expectedGst)
    {
        var breakdown = RetailPricingCalculator.ExtractInclusiveGst(inclusiveAmount, gstPercent);

        Assert.Equal(expectedTaxable, breakdown.TaxableAmount);
        Assert.Equal(expectedGst, breakdown.GstAmount);
        Assert.Equal(inclusiveAmount, breakdown.TotalAmount);
        Assert.Equal(breakdown.TotalAmount, breakdown.TaxableAmount + breakdown.GstAmount);
    }

    [Theory]
    [InlineData(-0.01, 12)]
    [InlineData(100, -1)]
    [InlineData(100, 101)]
    public void ExtractInclusiveGst_InvalidInputs_ThrowsArgumentOutOfRangeException(
        decimal inclusiveAmount,
        decimal gstPercent)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RetailPricingCalculator.ExtractInclusiveGst(inclusiveAmount, gstPercent));
    }

    [Theory]
    [InlineData(100, 0, 0.00, 100.00)]
    [InlineData(100, 5, 5.00, 105.00)]
    [InlineData(100, 12, 12.00, 112.00)]
    [InlineData(100, 18, 18.00, 118.00)]
    [InlineData(89.29, 12, 10.71, 100.00)]
    public void CalculateExclusiveGst_ComputesGstAndTotal(
        decimal taxableAmount,
        decimal gstPercent,
        decimal expectedGst,
        decimal expectedTotal)
    {
        var breakdown = RetailPricingCalculator.CalculateExclusiveGst(taxableAmount, gstPercent);

        Assert.Equal(taxableAmount, breakdown.TaxableAmount);
        Assert.Equal(expectedGst, breakdown.GstAmount);
        Assert.Equal(expectedTotal, breakdown.TotalAmount);
    }

    [Theory]
    [InlineData(-1, 12)]
    [InlineData(100, -0.5)]
    [InlineData(100, 100.1)]
    public void CalculateExclusiveGst_InvalidInputs_ThrowsArgumentOutOfRangeException(
        decimal taxableAmount,
        decimal gstPercent)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RetailPricingCalculator.CalculateExclusiveGst(taxableAmount, gstPercent));
    }

    [Theory]
    [InlineData(2, 10, false, 20)]
    [InlineData(2, 10, true, 2)]
    [InlineData(5, 1, false, 5)]
    [InlineData(5, 1, true, 5)]
    [InlineData(0, 10, false, 0)]
    [InlineData(0, 10, true, 0)]
    public void ToBaseUnits_ComputesStripAndLooseUnits(
        int quantity,
        int unitsPerStrip,
        bool isLoose,
        int expectedBaseUnits)
    {
        var actual = RetailPricingCalculator.ToBaseUnits(quantity, unitsPerStrip, isLoose);

        Assert.Equal(expectedBaseUnits, actual);
    }

    [Theory]
    [InlineData(-1, 10, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, -5, true)]
    [InlineData(int.MaxValue, 2, false)]
    public void ToBaseUnits_InvalidInputs_ThrowsArgumentOutOfRangeException(
        int quantity,
        int unitsPerStrip,
        bool isLoose)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RetailPricingCalculator.ToBaseUnits(quantity, unitsPerStrip, isLoose));
    }

    [Theory]
    [InlineData(20, 10, "2 strips")]
    [InlineData(10, 10, "1 strip")]
    [InlineData(24, 10, "2 strips + 4 tabs")]
    [InlineData(11, 10, "1 strip + 1 tab")]
    [InlineData(4, 10, "4 tabs")]
    [InlineData(1, 10, "1 tab")]
    [InlineData(0, 10, "0")]
    [InlineData(15, 1, "15")]
    [InlineData(0, 1, "0")]
    public void FormatStockDisplay_FormatsStripsRemainderZeroAndSingleUnit(
        int baseUnits,
        int unitsPerStrip,
        string expected)
    {
        var actual = RetailPricingCalculator.FormatStockDisplay(baseUnits, unitsPerStrip);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(10, 0)]
    [InlineData(10, -2)]
    public void FormatStockDisplay_InvalidInputs_ThrowsArgumentOutOfRangeException(
        int baseUnits,
        int unitsPerStrip)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RetailPricingCalculator.FormatStockDisplay(baseUnits, unitsPerStrip));
    }
}
