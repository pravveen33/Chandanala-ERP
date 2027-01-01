namespace Chandanala.ERP.Application.Operations.Sales;

public interface IB2BPricingCalculator
{
    WholesaleOrderLineDraftDto CalculateLine(WholesaleOrderLinePricingInput input);
}
