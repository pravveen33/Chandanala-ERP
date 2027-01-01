namespace Chandanala.ERP.Application.Operations.Sales;

public enum B2BPricingBasis
{
    Ptr = 1,
    MrpExGst = 2,
    Landing = 3
}

public static class B2BPricingBlockReasons
{
    public const string MrpCeilingExceeded = "MRP_CEILING_EXCEEDED";
    public const string BelowLandingFloor = "BELOW_LANDING_FLOOR";
}

public sealed record B2BCustomerMarginRuleDto(
    B2BPricingBasis Basis,
    decimal MarginOrDiscountPercent);

public sealed record WholesaleOrderLinePricingInput(
    Guid MedicineId,
    Guid BatchId,
    string BatchNumber,
    int Quantity,
    decimal Ptr,
    decimal Mrp,
    decimal LandingRate,
    decimal GstPercentage,
    B2BCustomerMarginRuleDto Rule,
    string? SoldUnitLabel = null,
    decimal? ConversionFactor = null);

public sealed record WholesaleOrderLineDraftDto(
    Guid MedicineId,
    Guid BatchId,
    string BatchNumber,
    int Quantity,
    B2BPricingBasis PricingBasis,
    decimal Mrp,
    decimal MrpExGst,
    decimal Ptr,
    decimal LandingRate,
    decimal GstPercentage,
    decimal AppliedPercent,
    decimal ComputedUnitPrice,
    decimal LineSubtotal,
    decimal LineGstAmount,
    decimal LineTotal,
    bool IsBlocked,
    IReadOnlyList<string> BlockingReasons,
    string? SoldUnitLabel = null,
    decimal? ConversionFactor = null);

public sealed record SavePricedWholesaleDraftRequest(
    string DraftNumber,
    DateOnly OrderDate,
    string PaymentMode,
    string? CustomerName,
    string? CustomerPhone,
    string? DoctorName,
    string? Remarks,
    IReadOnlyList<WholesaleOrderLinePricingInput> Lines,
    decimal RoundOff = 0m,
    WholesaleCreditEvaluationInput? CreditProfile = null);
