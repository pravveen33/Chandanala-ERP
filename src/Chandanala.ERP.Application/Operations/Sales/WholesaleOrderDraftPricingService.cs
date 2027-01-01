namespace Chandanala.ERP.Application.Operations.Sales;

public sealed class WholesaleOrderDraftPricingService
{
    private readonly IB2BPricingCalculator _pricingCalculator;
    private readonly IWholesaleDraftOrderService _draftOrderService;

    public WholesaleOrderDraftPricingService(
        IB2BPricingCalculator pricingCalculator,
        IWholesaleDraftOrderService draftOrderService)
    {
        _pricingCalculator = pricingCalculator ?? throw new ArgumentNullException(nameof(pricingCalculator));
        _draftOrderService = draftOrderService ?? throw new ArgumentNullException(nameof(draftOrderService));
    }

    public IReadOnlyList<WholesaleOrderLineDraftDto> PriceLines(
        IReadOnlyList<WholesaleOrderLinePricingInput> inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        return inputs.Select(_pricingCalculator.CalculateLine).ToList();
    }

    public async Task<Guid> SavePricedDraftAsync(
        SavePricedWholesaleDraftRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Lines.Count == 0)
            throw new InvalidOperationException("Cannot save a draft order with no line items.");

        var pricedLines = PriceLines(request.Lines);
        var blocked = pricedLines.Where(l => l.IsBlocked).ToList();
        if (blocked.Count > 0)
        {
            var summary = string.Join(
                "; ",
                blocked.Select(l => $"{l.BatchNumber}: {string.Join(", ", l.BlockingReasons)}"));
            throw new InvalidOperationException($"Draft order contains blocked pricing lines ({summary}).");
        }

        var subtotal = Math.Round(pricedLines.Sum(l => l.LineSubtotal), 2, MidpointRounding.AwayFromZero);
        var gstAmount = Math.Round(pricedLines.Sum(l => l.LineGstAmount), 2, MidpointRounding.AwayFromZero);
        var grandTotal = Math.Round(subtotal + gstAmount + request.RoundOff, 2, MidpointRounding.AwayFromZero);

        var lineInputs = pricedLines
            .Select(l => new DraftOrderLineInput(
                MedicineId: l.MedicineId,
                BatchId: l.BatchId,
                BatchNumber: l.BatchNumber,
                Quantity: l.Quantity,
                UnitPrice: l.ComputedUnitPrice,
                Mrp: l.Mrp,
                DiscountPercentage: l.PricingBasis == B2BPricingBasis.Landing ? 0m : l.AppliedPercent,
                GstPercentage: l.GstPercentage,
                LineTotal: l.LineTotal,
                CostRateSnapshot: l.LandingRate,
                SoldUnitLabel: l.SoldUnitLabel,
                ConversionFactor: l.ConversionFactor))
            .ToList();

        return await _draftOrderService.SaveDraftAsync(
            new SaveDraftOrderRequest(
                DraftNumber: request.DraftNumber,
                OrderDate: request.OrderDate,
                Subtotal: subtotal,
                DiscountAmount: 0m,
                GstAmount: gstAmount,
                RoundOff: request.RoundOff,
                GrandTotal: grandTotal,
                PaymentMode: request.PaymentMode,
                CustomerName: request.CustomerName,
                CustomerPhone: request.CustomerPhone,
                DoctorName: request.DoctorName,
                Remarks: request.Remarks,
                Lines: lineInputs),
            ct);
    }
}
