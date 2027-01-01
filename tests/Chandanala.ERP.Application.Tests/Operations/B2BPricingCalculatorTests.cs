using Chandanala.ERP.Application.Operations.Sales;

namespace Chandanala.ERP.Application.Tests.Operations;

public sealed class B2BPricingCalculatorTests
{
    private readonly B2BPricingCalculator _calculator = new();

    private static WholesaleOrderLinePricingInput MakeInput(
        int quantity = 10,
        decimal ptr = 100m,
        decimal mrp = 134.40m,
        decimal landingRate = 80m,
        decimal gstPercentage = 12m,
        B2BPricingBasis basis = B2BPricingBasis.Ptr,
        decimal marginOrDiscountPercent = 5m) =>
        new(
            MedicineId: Guid.NewGuid(),
            BatchId: Guid.NewGuid(),
            BatchNumber: "B-WHL-01",
            Quantity: quantity,
            Ptr: ptr,
            Mrp: mrp,
            LandingRate: landingRate,
            GstPercentage: gstPercentage,
            Rule: new B2BCustomerMarginRuleDto(basis, marginOrDiscountPercent));

    [Fact]
    public void CalculateLine_PtrBasis_AppliesDiscountOffPtr()
    {
        var result = _calculator.CalculateLine(MakeInput(
            quantity: 4,
            ptr: 100m,
            mrp: 134.40m,
            landingRate: 80m,
            gstPercentage: 12m,
            basis: B2BPricingBasis.Ptr,
            marginOrDiscountPercent: 10m));

        Assert.Equal(B2BPricingBasis.Ptr, result.PricingBasis);
        Assert.Equal(120.00m, result.MrpExGst);
        Assert.Equal(90.00m, result.ComputedUnitPrice);
        Assert.Equal(360.00m, result.LineSubtotal);
        Assert.Equal(43.20m, result.LineGstAmount);
        Assert.Equal(403.20m, result.LineTotal);
        Assert.False(result.IsBlocked);
        Assert.Empty(result.BlockingReasons);
    }

    [Fact]
    public void CalculateLine_MrpExGstBasis_AppliesMarginOffBackCalculatedMrpExGst()
    {
        var result = _calculator.CalculateLine(MakeInput(
            quantity: 2,
            ptr: 100m,
            mrp: 134.40m,
            landingRate: 80m,
            gstPercentage: 12m,
            basis: B2BPricingBasis.MrpExGst,
            marginOrDiscountPercent: 20m));

        Assert.Equal(B2BPricingBasis.MrpExGst, result.PricingBasis);
        Assert.Equal(120.00m, result.MrpExGst);
        Assert.Equal(96.00m, result.ComputedUnitPrice);
        Assert.Equal(192.00m, result.LineSubtotal);
        Assert.Equal(23.04m, result.LineGstAmount);
        Assert.Equal(215.04m, result.LineTotal);
        Assert.False(result.IsBlocked);
        Assert.Empty(result.BlockingReasons);
    }

    [Fact]
    public void CalculateLine_LandingBasis_AppliesMarkupOverLandingRate()
    {
        var result = _calculator.CalculateLine(MakeInput(
            quantity: 5,
            ptr: 100m,
            mrp: 134.40m,
            landingRate: 80m,
            gstPercentage: 12m,
            basis: B2BPricingBasis.Landing,
            marginOrDiscountPercent: 15m));

        Assert.Equal(B2BPricingBasis.Landing, result.PricingBasis);
        Assert.Equal(92.00m, result.ComputedUnitPrice);
        Assert.Equal(460.00m, result.LineSubtotal);
        Assert.Equal(55.20m, result.LineGstAmount);
        Assert.Equal(515.20m, result.LineTotal);
        Assert.False(result.IsBlocked);
        Assert.Empty(result.BlockingReasons);
    }

    [Fact]
    public void CalculateLine_ExceedingMrpExGst_SurfacesCeilingBlockWithoutClamping()
    {
        var result = _calculator.CalculateLine(MakeInput(
            ptr: 130m,
            mrp: 134.40m,
            landingRate: 80m,
            gstPercentage: 12m,
            basis: B2BPricingBasis.Ptr,
            marginOrDiscountPercent: 0m));

        Assert.Equal(120.00m, result.MrpExGst);
        Assert.Equal(130.00m, result.ComputedUnitPrice);
        Assert.True(result.IsBlocked);
        Assert.Contains(B2BPricingBlockReasons.MrpCeilingExceeded, result.BlockingReasons);
    }

    [Fact]
    public void CalculateLine_BelowLandingFloor_SurfacesFloorBlockWithoutClamping()
    {
        var result = _calculator.CalculateLine(MakeInput(
            ptr: 100m,
            mrp: 134.40m,
            landingRate: 80m,
            gstPercentage: 12m,
            basis: B2BPricingBasis.Ptr,
            marginOrDiscountPercent: 30m));

        Assert.Equal(70.00m, result.ComputedUnitPrice);
        Assert.True(result.IsBlocked);
        Assert.Contains(B2BPricingBlockReasons.BelowLandingFloor, result.BlockingReasons);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void CalculateLine_InvalidQuantity_ThrowsArgumentOutOfRangeException(int invalidQty)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _calculator.CalculateLine(MakeInput(quantity: invalidQty)));
    }

    [Fact]
    public async Task WholesaleOrderDraftPricingService_BlocksSaveWhenAnyLineIsBlocked()
    {
        var draftSpy = new SpyDraftOrderService();
        var service = new WholesaleOrderDraftPricingService(_calculator, draftSpy);

        var request = new SavePricedWholesaleDraftRequest(
            DraftNumber: "DRF-WHL-0001",
            OrderDate: new DateOnly(2027, 1, 1),
            PaymentMode: "Credit",
            CustomerName: "Sri Sai Medicals",
            CustomerPhone: "9876543210",
            DoctorName: null,
            Remarks: null,
            Lines:
            [
                MakeInput(ptr: 100m, mrp: 134.40m, landingRate: 80m, gstPercentage: 12m, basis: B2BPricingBasis.Ptr, marginOrDiscountPercent: 30m)
            ]);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.SavePricedDraftAsync(request));
        Assert.Contains(B2BPricingBlockReasons.BelowLandingFloor, ex.Message);
        Assert.Null(draftSpy.LastSavedRequest);
    }

    [Fact]
    public async Task WholesaleOrderDraftPricingService_SavesDraftWhenAllLinesPassPricingChecks()
    {
        var draftSpy = new SpyDraftOrderService();
        var service = new WholesaleOrderDraftPricingService(_calculator, draftSpy);

        var request = new SavePricedWholesaleDraftRequest(
            DraftNumber: "DRF-WHL-0002",
            OrderDate: new DateOnly(2027, 1, 1),
            PaymentMode: "Credit",
            CustomerName: "Sri Sai Medicals",
            CustomerPhone: "9876543210",
            DoctorName: null,
            Remarks: "Priced draft",
            Lines:
            [
                MakeInput(quantity: 10, ptr: 100m, mrp: 134.40m, landingRate: 80m, gstPercentage: 12m, basis: B2BPricingBasis.Ptr, marginOrDiscountPercent: 10m)
            ]);

        var id = await service.SavePricedDraftAsync(request);

        Assert.Equal(draftSpy.ReturnedId, id);
        Assert.NotNull(draftSpy.LastSavedRequest);
        Assert.Equal(900.00m, draftSpy.LastSavedRequest!.Subtotal);
        Assert.Equal(108.00m, draftSpy.LastSavedRequest.GstAmount);
        Assert.Equal(1008.00m, draftSpy.LastSavedRequest.GrandTotal);
        Assert.Single(draftSpy.LastSavedRequest.Lines);
        Assert.Equal(90.00m, draftSpy.LastSavedRequest.Lines[0].UnitPrice);
    }

    private sealed class SpyDraftOrderService : IWholesaleDraftOrderService
    {
        public Guid ReturnedId { get; } = Guid.NewGuid();
        public SaveDraftOrderRequest? LastSavedRequest { get; private set; }

        public Task<Guid> SaveDraftAsync(SaveDraftOrderRequest request, CancellationToken ct = default)
        {
            LastSavedRequest = request;
            return Task.FromResult(ReturnedId);
        }

        public Task<ConvertDraftToSaleResult> ConvertDraftToSaleAsync(ConvertDraftToSaleRequest request, CancellationToken ct = default)
            => throw new NotSupportedException();
    }
}
