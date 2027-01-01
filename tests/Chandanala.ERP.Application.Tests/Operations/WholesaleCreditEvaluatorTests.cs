using Chandanala.ERP.Application.Operations.Sales;

namespace Chandanala.ERP.Application.Tests.Operations;

public sealed class WholesaleCreditEvaluatorTests
{
    private readonly WholesaleCreditEvaluator _evaluator = new();
    private static readonly DateOnly AsOf = new(2027, 1, 1);

    [Fact]
    public void Evaluate_ValidCreditSaleWithinLimitAndLicense_Passes()
    {
        var result = _evaluator.Evaluate(new WholesaleCreditEvaluationInput(
            PaymentMode: "Credit",
            OrderTotal: 1500.00m,
            AsOfDate: AsOf,
            CreditLimit: 5000.00m,
            CurrentOutstanding: 2000.00m,
            IsCreditHold: false,
            CreditDays: 30,
            OldestUnpaidInvoiceDueDate: new DateOnly(2027, 1, 15),
            DrugLicenseNumber: "DL-TS-20B-12345",
            DrugLicenseExpiryDate: new DateOnly(2028, 3, 31),
            RequireDrugLicense: true));

        Assert.True(result.IsCreditSale);
        Assert.False(result.IsBlocked);
        Assert.Empty(result.BlockingReasons);
        Assert.Equal(3500.00m, result.ProjectedOutstanding);
        Assert.Equal(3000.00m, result.AvailableCredit);
    }

    [Fact]
    public void Evaluate_CreditLimitExceeded_BlocksWithNegativeAvailableCreditWhenAlreadyOver()
    {
        var result = _evaluator.Evaluate(new WholesaleCreditEvaluationInput(
            PaymentMode: "Credit",
            OrderTotal: 500.00m,
            AsOfDate: AsOf,
            CreditLimit: 2000.00m,
            CurrentOutstanding: 2200.00m));

        Assert.True(result.IsBlocked);
        Assert.Contains(WholesaleCreditBlockReasons.CreditLimitExceeded, result.BlockingReasons);
        Assert.Equal(-200.00m, result.AvailableCredit);
        Assert.Equal(2700.00m, result.ProjectedOutstanding);
    }

    [Fact]
    public void Evaluate_CreditHoldAndOverdueInvoice_ReturnsAllBlockingReasons()
    {
        var result = _evaluator.Evaluate(new WholesaleCreditEvaluationInput(
            PaymentMode: "Credit",
            OrderTotal: 1000.00m,
            AsOfDate: AsOf,
            CreditLimit: 1000.00m,
            CurrentOutstanding: 500.00m,
            IsCreditHold: true,
            OldestUnpaidInvoiceDueDate: new DateOnly(2026, 12, 20),
            DrugLicenseNumber: "DL-EXP",
            DrugLicenseExpiryDate: new DateOnly(2026, 12, 31),
            RequireDrugLicense: true));

        Assert.True(result.IsBlocked);
        Assert.Contains(WholesaleCreditBlockReasons.CreditHold, result.BlockingReasons);
        Assert.Contains(WholesaleCreditBlockReasons.OverdueInvoice, result.BlockingReasons);
        Assert.Contains(WholesaleCreditBlockReasons.CreditLimitExceeded, result.BlockingReasons);
        Assert.Contains(WholesaleCreditBlockReasons.DrugLicenseMissingOrExpired, result.BlockingReasons);
    }

    [Fact]
    public void Evaluate_InvalidCreditTerms_BlocksWithReasonCode()
    {
        var result = _evaluator.Evaluate(new WholesaleCreditEvaluationInput(
            PaymentMode: "Credit",
            OrderTotal: -10m,
            AsOfDate: AsOf,
            CreditLimit: -100m,
            CurrentOutstanding: -5m,
            CreditDays: -1));

        Assert.True(result.IsBlocked);
        Assert.Contains(WholesaleCreditBlockReasons.InvalidCreditTerms, result.BlockingReasons);
    }

    [Fact]
    public void Evaluate_CashSaleWithMissingRequiredDrugLicense_StillBlocksOnCompliance()
    {
        var result = _evaluator.Evaluate(new WholesaleCreditEvaluationInput(
            PaymentMode: "Cash",
            OrderTotal: 1200.00m,
            AsOfDate: AsOf,
            IsCreditHold: true,
            OldestUnpaidInvoiceDueDate: new DateOnly(2026, 12, 1),
            RequireDrugLicense: true));

        Assert.False(result.IsCreditSale);
        Assert.True(result.IsBlocked);
        Assert.Single(result.BlockingReasons);
        Assert.Equal(WholesaleCreditBlockReasons.DrugLicenseMissingOrExpired, result.BlockingReasons[0]);
    }

    [Fact]
    public async Task WholesaleOrderDraftPricingService_BlocksSaveWhenCreditProfileFails()
    {
        var spy = new SpyDraftOrderService();
        var service = new WholesaleOrderDraftPricingService(new B2BPricingCalculator(), spy, _evaluator);

        var request = new SavePricedWholesaleDraftRequest(
            DraftNumber: "DRF-WHL-200",
            OrderDate: AsOf,
            PaymentMode: "Credit",
            CustomerName: "ABC Medicals",
            CustomerPhone: null,
            DoctorName: null,
            Remarks: null,
            Lines:
            [
                new WholesaleOrderLinePricingInput(
                    MedicineId: Guid.NewGuid(),
                    BatchId: Guid.NewGuid(),
                    BatchNumber: "B-101",
                    Quantity: 10,
                    Ptr: 100m,
                    Mrp: 150m,
                    LandingRate: 80m,
                    GstPercentage: 12m,
                    Rule: new B2BCustomerMarginRuleDto(B2BPricingBasis.Ptr, 5m))
            ],
            CreditProfile: new WholesaleCreditEvaluationInput(
                PaymentMode: "Credit",
                OrderTotal: 0m,
                AsOfDate: AsOf,
                CreditLimit: 500m,
                CurrentOutstanding: 100m,
                IsCreditHold: true));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.SavePricedDraftAsync(request));

        Assert.Contains(WholesaleCreditBlockReasons.CreditHold, ex.Message);
        Assert.Contains(WholesaleCreditBlockReasons.CreditLimitExceeded, ex.Message);
        Assert.Equal(0, spy.SaveCalls);
    }

    private sealed class SpyDraftOrderService : IWholesaleDraftOrderService
    {
        public int SaveCalls { get; private set; }

        public Task<Guid> SaveDraftAsync(SaveDraftOrderRequest request, CancellationToken ct = default)
        {
            SaveCalls++;
            return Task.FromResult(Guid.NewGuid());
        }

        public Task<ConvertDraftToSaleResult> ConvertDraftToSaleAsync(ConvertDraftToSaleRequest request, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }
}
