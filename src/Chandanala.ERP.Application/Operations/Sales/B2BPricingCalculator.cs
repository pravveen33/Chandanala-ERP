namespace Chandanala.ERP.Application.Operations.Sales;

public sealed class B2BPricingCalculator : IB2BPricingCalculator
{
    public WholesaleOrderLineDraftDto CalculateLine(WholesaleOrderLinePricingInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(input.Rule);

        if (input.Quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(input.Quantity), input.Quantity, "Order line quantity must be greater than zero.");

        if (input.Ptr < 0m)
            throw new ArgumentOutOfRangeException(nameof(input.Ptr), input.Ptr, "PTR cannot be negative.");

        if (input.Mrp < 0m)
            throw new ArgumentOutOfRangeException(nameof(input.Mrp), input.Mrp, "MRP cannot be negative.");

        if (input.LandingRate < 0m)
            throw new ArgumentOutOfRangeException(nameof(input.LandingRate), input.LandingRate, "Landing rate cannot be negative.");

        if (input.GstPercentage < 0m)
            throw new ArgumentOutOfRangeException(nameof(input.GstPercentage), input.GstPercentage, "GST percentage cannot be negative.");

        if (!Enum.IsDefined(input.Rule.Basis))
            throw new ArgumentOutOfRangeException(nameof(input.Rule), input.Rule.Basis, "Unsupported B2B pricing basis.");

        var mrpExGst = Round2(input.Mrp / (1m + (input.GstPercentage / 100m)));
        var landingFloor = Round2(input.LandingRate);
        var ratePct = input.Rule.MarginOrDiscountPercent;

        var computedUnitPrice = input.Rule.Basis switch
        {
            B2BPricingBasis.Ptr => Round2(input.Ptr * (1m - (ratePct / 100m))),
            B2BPricingBasis.MrpExGst => Round2(mrpExGst * (1m - (ratePct / 100m))),
            B2BPricingBasis.Landing => Round2(input.LandingRate * (1m + (ratePct / 100m))),
            _ => throw new ArgumentOutOfRangeException(nameof(input.Rule), input.Rule.Basis, "Unsupported B2B pricing basis.")
        };

        // Surface ceiling/floor violations inline without silently clamping ComputedUnitPrice.
        var blockingReasons = new List<string>();
        if (computedUnitPrice > mrpExGst)
            blockingReasons.Add(B2BPricingBlockReasons.MrpCeilingExceeded);

        if (computedUnitPrice < landingFloor)
            blockingReasons.Add(B2BPricingBlockReasons.BelowLandingFloor);

        var lineSubtotal = Round2(computedUnitPrice * input.Quantity);
        var lineGstAmount = Round2(lineSubtotal * (input.GstPercentage / 100m));
        var lineTotal = Round2(lineSubtotal + lineGstAmount);

        return new WholesaleOrderLineDraftDto(
            MedicineId: input.MedicineId,
            BatchId: input.BatchId,
            BatchNumber: input.BatchNumber,
            Quantity: input.Quantity,
            PricingBasis: input.Rule.Basis,
            Mrp: Round2(input.Mrp),
            MrpExGst: mrpExGst,
            Ptr: Round2(input.Ptr),
            LandingRate: landingFloor,
            GstPercentage: input.GstPercentage,
            AppliedPercent: ratePct,
            ComputedUnitPrice: computedUnitPrice,
            LineSubtotal: lineSubtotal,
            LineGstAmount: lineGstAmount,
            LineTotal: lineTotal,
            IsBlocked: blockingReasons.Count > 0,
            BlockingReasons: blockingReasons,
            SoldUnitLabel: input.SoldUnitLabel,
            ConversionFactor: input.ConversionFactor);
    }

    private static decimal Round2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
