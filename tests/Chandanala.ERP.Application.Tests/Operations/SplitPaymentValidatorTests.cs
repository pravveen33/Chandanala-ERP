using Chandanala.ERP.Application.Operations.Sales;
using Chandanala.ERP.Domain.Operations.Entities;

namespace Chandanala.ERP.Application.Tests.Operations;

public sealed class SplitPaymentValidatorTests
{
    [Fact]
    public void ValidateAndNormalize_CashWithOverTender_ComputesChangeReturned()
    {
        var result = SplitPaymentValidator.ValidateAndNormalize(
            [new SalePaymentLegCommand("cash", 350.50m, TenderedAmount: 500m)],
            grandTotal: 350.50m,
            customerId: null);

        var leg = Assert.Single(result);
        Assert.Equal("CASH", leg.TenderMode);
        Assert.Equal(350.50m, leg.Amount);
        Assert.Equal(500m, leg.TenderedAmount);
        Assert.Equal(149.50m, leg.ChangeReturned);
        Assert.Null(leg.ReferenceNo);
    }

    [Fact]
    public void ValidateAndNormalize_UpiMissingUtr_Throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            SplitPaymentValidator.ValidateAndNormalize(
                [new SalePaymentLegCommand("UPI", 200m, ReferenceNo: "   ")],
                grandTotal: 200m,
                customerId: null));

        Assert.Contains("UTR", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateAndNormalize_SumMismatch_Throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            SplitPaymentValidator.ValidateAndNormalize(
                [
                    new SalePaymentLegCommand("CASH", 100m),
                    new SalePaymentLegCommand("CARD", 150m)
                ],
                grandTotal: 300m,
                customerId: null));

        Assert.Contains("GrandTotal", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    public void ValidateAndNormalize_ZeroOrNegativeTender_Throws(decimal amount)
    {
        Assert.Throws<InvalidOperationException>(() =>
            SplitPaymentValidator.ValidateAndNormalize(
                [new SalePaymentLegCommand("CASH", amount)],
                grandTotal: 100m,
                customerId: null));
    }

    [Fact]
    public void ValidateAndNormalize_CreditWithoutCustomerId_Throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            SplitPaymentValidator.ValidateAndNormalize(
                [
                    new SalePaymentLegCommand("CASH", 100m),
                    new SalePaymentLegCommand("CREDIT", 200m)
                ],
                grandTotal: 300m,
                customerId: null));

        Assert.Contains("CustomerId", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateAndNormalize_NonCashOverTender_Throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            SplitPaymentValidator.ValidateAndNormalize(
                [new SalePaymentLegCommand("CARD", 200m, TenderedAmount: 250m)],
                grandTotal: 200m,
                customerId: null));
    }

    [Fact]
    public void SalePaymentCreate_EnforcesCashChangeAndUpiUtr()
    {
        var saleId = Guid.NewGuid();
        var cash = SalePayment.Create(saleId, "cash", 275.25m, tenderedAmount: 300m);
        Assert.Equal("CASH", cash.TenderMode);
        Assert.Equal(24.75m, cash.ChangeReturned);

        Assert.Throws<ArgumentException>(() => SalePayment.Create(saleId, "UPI", 100m, referenceNo: null));
        Assert.Throws<ArgumentOutOfRangeException>(() => SalePayment.Create(saleId, "CASH", 0m));
        Assert.Throws<ArgumentException>(() => SalePayment.Create(saleId, "CARD", 100m, tenderedAmount: 120m));
    }
}
