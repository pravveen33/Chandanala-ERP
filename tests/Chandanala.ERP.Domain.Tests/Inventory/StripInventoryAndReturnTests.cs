using ChandanalaCore.Inventory;

namespace Chandanala.ERP.Domain.Tests.Inventory;

public sealed class StripInventoryAndReturnTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0, 0, 10, 0)]
    [InlineData(2, 3, 10, 23)]
    [InlineData(1, 0, 15, 15)]
    [InlineData(0, 7, 15, 7)]
    public void ToTablets_ReturnsExactAtomicCount(int strips, int loose, int tabletsPerStrip, int expected)
    {
        Assert.Equal(expected, StripStockMath.ToTablets(strips, loose, tabletsPerStrip));
    }

    [Theory]
    [InlineData(0, 10, 0, 0)]
    [InlineData(23, 10, 2, 3)]
    [InlineData(30, 15, 2, 0)]
    [InlineData(7, 15, 0, 7)]
    public void SplitTablets_ReturnsStripsAndRemainder(int totalTablets, int tabletsPerStrip, int expectedStrips, int expectedLoose)
    {
        var (strips, loose) = StripStockMath.SplitTablets(totalTablets, tabletsPerStrip);
        Assert.Equal(expectedStrips, strips);
        Assert.Equal(expectedLoose, loose);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-10)]
    public void StripStockMath_ThrowsWhenTabletsPerStripNotPositive(int invalidTabletsPerStrip)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => StripStockMath.ToTablets(1, 2, invalidTabletsPerStrip));
        Assert.Throws<ArgumentOutOfRangeException>(() => StripStockMath.SplitTablets(12, invalidTabletsPerStrip));
    }

    [Fact]
    public void ReturnAdjustmentCalculator_ProratesPartialMixedReturnWithoutRefundingFullStripMrp()
    {
        // Sold 1 strip + 4 loose tablets = 14 tablets (10/strip, Strip MRP = ₹100 => ₹10/tab)
        // Sold line total = ₹140 (no discount). Return 0 strips + 4 loose tablets => ₹40.00 (NOT ₹100.00)
        var snapshot = DrugComplianceMeta.Create("30049099", "H", "ROOM_TEMP", true, "CIMS-2026-12");

        var result = ReturnAdjustmentCalculator.Calculate(new ReturnAdjustmentRequest(
            ProductId: Guid.NewGuid(),
            BatchNumber: "BATCH-001",
            ExpiryDate: new DateOnly(2027, 12, 31),
            ReturnDate: new DateOnly(2026, 12, 28),
            TabletsPerStrip: 10,
            StripMrp: 100m,
            SoldLineTotal: 140m,
            SoldTotalTablets: 14,
            ReturnedStrips: 0,
            ReturnedLooseTablets: 4,
            IsSealBroken: false,
            ReferenceDocNo: "RET-2026-001",
            InvoiceComplianceSnapshot: snapshot,
            CreatedAtUtc: FixedNow));

        Assert.False(result.IsQuarantined);
        Assert.Equal(4, result.ReturnedTotalTablets);
        Assert.Equal(40.00m, result.RefundAmount);
        Assert.Equal(10.00m, result.EffectivePerTabletRate);
        Assert.Equal(4, result.RestockedSellableTablets);
        Assert.Equal(StockMovementType.ReturnLooseTablet, result.PrimaryMovementType);
        Assert.NotNull(result.LedgerEntry);
        Assert.Equal(4, result.LedgerEntry!.DeltaTablets);

        // Mutating/replacing catalog metadata later never alters preserved historical snapshot
        var updatedCatalogMeta = snapshot with { HsnCode = "99999999", ScheduleCategory = "H1", IndexSource = "MIMS-2027-01" };
        Assert.Equal("30049099", result.PreservedComplianceSnapshot.HsnCode);
        Assert.Equal("H", result.PreservedComplianceSnapshot.ScheduleCategory);
        Assert.Equal("CIMS-2026-12", result.LedgerEntry.ComplianceSnapshot!.IndexSource);
        Assert.NotEqual(updatedCatalogMeta, result.PreservedComplianceSnapshot);
    }

    [Theory]
    [InlineData(true, false, "Expired batch")]
    [InlineData(false, true, "Broken seal / damaged")]
    [InlineData(true, true, "Expired and broken seal")]
    public void ReturnAdjustmentCalculator_RoutesExpiredOrBrokenSealToShortageWriteOffQuarantine(
        bool isExpired,
        bool isSealBroken,
        string expectedReason)
    {
        var returnDate = new DateOnly(2026, 12, 28);
        var expiryDate = isExpired ? returnDate.AddDays(-1) : returnDate.AddMonths(6);
        var snapshot = DrugComplianceMeta.Create("3004", "H1", "REFRIGERATED", true, "MIMS-2026");

        var result = ReturnAdjustmentCalculator.Calculate(new ReturnAdjustmentRequest(
            ProductId: Guid.NewGuid(),
            BatchNumber: "BATCH-EXP",
            ExpiryDate: expiryDate,
            ReturnDate: returnDate,
            TabletsPerStrip: 10,
            StripMrp: 200m,
            SoldLineTotal: 200m,
            SoldTotalTablets: 10,
            ReturnedStrips: 1,
            ReturnedLooseTablets: 0,
            IsSealBroken: isSealBroken,
            ReferenceDocNo: "RET-Q-001",
            InvoiceComplianceSnapshot: snapshot,
            CreatedAtUtc: FixedNow));

        Assert.True(result.IsQuarantined);
        Assert.Equal(expectedReason, result.QuarantineReason);
        Assert.Equal(0, result.RestockedSellableTablets);
        Assert.Equal(StockMovementType.ShortageWriteOff, result.PrimaryMovementType);
        Assert.NotNull(result.LedgerEntry);
        Assert.Equal(-10, result.LedgerEntry!.DeltaTablets);
        Assert.Equal(StockMovementType.ShortageWriteOff, result.LedgerEntry.Type);
    }
}
