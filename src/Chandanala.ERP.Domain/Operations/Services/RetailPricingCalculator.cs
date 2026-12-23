namespace Chandanala.ERP.Domain.Operations.Services;

/// <summary>
/// Breakdown of a tax-inclusive or tax-exclusive amount into taxable base, GST, and total.
/// </summary>
public readonly record struct GstBreakdown(
    decimal TaxableAmount,
    decimal GstAmount,
    decimal TotalAmount);

/// <summary>
/// Pure, stateless pricing and unit-conversion helpers for retail pharmacy billing.
/// </summary>
public static class RetailPricingCalculator
{
    public static decimal CalculateUnitPriceFromPack(decimal packPrice, decimal unitsPerPack)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(packPrice);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(unitsPerPack, 0m);

        return Math.Round(packPrice / unitsPerPack, 4, MidpointRounding.AwayFromZero);
    }

    public static int ConvertPacksToUnits(int packCount, decimal unitsPerPack)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(packCount);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(unitsPerPack, 0m);

        var totalUnits = packCount * unitsPerPack;
        if (decimal.Truncate(totalUnits) != totalUnits)
            throw new ArgumentException("Total units must be a whole number.", nameof(unitsPerPack));

        if (totalUnits > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(packCount), "Total units exceed Int32.MaxValue.");

        return (int)totalUnits;
    }

    public static GstBreakdown ExtractInclusiveGst(decimal inclusiveAmount, decimal gstPercent)
    {
        ValidateGstInputs(inclusiveAmount, gstPercent, nameof(inclusiveAmount));

        var taxableAmount = Math.Round(
            inclusiveAmount * 100m / (100m + gstPercent),
            2,
            MidpointRounding.AwayFromZero);
        var gstAmount = inclusiveAmount - taxableAmount;

        return new GstBreakdown(taxableAmount, gstAmount, inclusiveAmount);
    }

    public static GstBreakdown CalculateExclusiveGst(decimal taxableAmount, decimal gstPercent)
    {
        ValidateGstInputs(taxableAmount, gstPercent, nameof(taxableAmount));

        var gstAmount = Math.Round(
            taxableAmount * gstPercent / 100m,
            2,
            MidpointRounding.AwayFromZero);
        var totalAmount = taxableAmount + gstAmount;

        return new GstBreakdown(taxableAmount, gstAmount, totalAmount);
    }

    private static void ValidateGstInputs(decimal amount, decimal gstPercent, string amountParamName)
    {
        if (amount < 0m)
            throw new ArgumentOutOfRangeException(amountParamName, "Amount cannot be negative.");

        if (gstPercent < 0m || gstPercent > 100m)
            throw new ArgumentOutOfRangeException(nameof(gstPercent), "GST % must be between 0 and 100.");
    }
}
