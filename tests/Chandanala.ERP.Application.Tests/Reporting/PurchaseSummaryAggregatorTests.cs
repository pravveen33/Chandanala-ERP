using Chandanala.ERP.Application.Reporting.Purchases;

namespace Chandanala.ERP.Application.Tests.Reporting;

public sealed class PurchaseSummaryAggregatorTests
{
    [Theory]
    [InlineData(2027, 3, 31, "2026-27")]
    [InlineData(2027, 4, 1, "2027-28")]
    [InlineData(2026, 12, 31, "2026-27")]
    [InlineData(2027, 1, 1, "2026-27")]
    public void GetIndianFinancialYear_RespectsApr1Boundary(int y, int m, int d, string expectedFy)
    {
        var fy = PurchaseSummaryAggregator.GetIndianFinancialYear(new DateOnly(y, m, d));
        Assert.Equal(expectedFy, fy);
    }

    [Fact]
    public void Aggregate_GrossMinusReturnMinusExpiry_PreventsDoubleNegationAndReconciles()
    {
        var tenantId = Guid.NewGuid();
        var supId = Guid.NewGuid();
        var daily = new List<PurchaseSummaryDailyRow>
        {
            new(tenantId, new DateOnly(2027, 3, 31), new DateOnly(2027, 3, 1), "2026-27", 2027,
                supId, "Maruthi Medical Agencies", "37AAAAA0000A1Z5",
                PurchaseBillCount: 2, GrossTaxable: 1000.00m, GrossCgst: 60.00m, GrossSgst: 60.00m, GrossIgst: 0m, GrossRoundOff: 0m, GrossTotal: 1120.00m,
                ReturnNoteCount: 1, ReturnTaxable: -200.00m, ReturnCgst: 0m, ReturnSgst: 0m, ReturnIgst: 0m, ReturnTotal: -200.00m,
                ExpiryNoteCount: 1, ExpiryTaxable: -120.00m, ExpiryCgst: 0m, ExpirySgst: 0m, ExpiryIgst: 0m, ExpiryTotal: -120.00m),
            new(tenantId, new DateOnly(2027, 4, 1), new DateOnly(2027, 4, 1), "2027-28", 2027,
                supId, "Maruthi Medical Agencies", "37AAAAA0000A1Z5",
                PurchaseBillCount: 1, GrossTaxable: 500.00m, GrossCgst: 30.00m, GrossSgst: 30.00m, GrossIgst: 0m, GrossRoundOff: 0m, GrossTotal: 560.00m,
                ReturnNoteCount: 0, ReturnTaxable: 0m, ReturnCgst: 0m, ReturnSgst: 0m, ReturnIgst: 0m, ReturnTotal: 0m,
                ExpiryNoteCount: 0, ExpiryTaxable: 0m, ExpiryCgst: 0m, ExpirySgst: 0m, ExpiryIgst: 0m, ExpiryTotal: 0m)
        };

        var dayRows = PurchaseSummaryAggregator.Aggregate(daily, PurchaseSummaryGroupBy.DayWise);
        var monthRows = PurchaseSummaryAggregator.Aggregate(daily, PurchaseSummaryGroupBy.Monthly);
        var fyRows = PurchaseSummaryAggregator.Aggregate(daily, PurchaseSummaryGroupBy.YearWise, PurchaseSummaryYearBasis.FinancialYear);
        var cyRows = PurchaseSummaryAggregator.Aggregate(daily, PurchaseSummaryGroupBy.YearWise, PurchaseSummaryYearBasis.CalendarYear);

        var mar31 = dayRows.Single(r => r.PeriodLabel == "2027-03-31");
        Assert.Equal(200.00m, mar31.ReturnTotal);
        Assert.Equal(120.00m, mar31.ExpiryTotal);
        Assert.Equal(800.00m, mar31.NetTotal); // 1120 - 200 - 120 (NOT 1120 + 200 + 120)
        Assert.Equal(680.00m, mar31.NetTaxable);

        var tDay = PurchaseSummaryAggregator.ComputeTotals(dayRows);
        var tMonth = PurchaseSummaryAggregator.ComputeTotals(monthRows);
        var tFy = PurchaseSummaryAggregator.ComputeTotals(fyRows);
        var tCy = PurchaseSummaryAggregator.ComputeTotals(cyRows);

        Assert.Equal(tDay, tMonth);
        Assert.Equal(tDay, tFy);
        Assert.Equal(tDay, tCy);
        Assert.Equal(1360.00m, tDay.NetTotal);
    }

    [Fact]
    public void ExportToUtf8Bytes_HasNoBom_AndIncludesGrossReturnExpiryNetColumns()
    {
        var row = new PurchaseSummaryRow(
            "2026-27", Guid.NewGuid(), "=Bad, \"Supplier\"", "37AAAAA0000A1Z5",
            3, 1000.00m, 60.00m, 60.00m, 0m, 0m, 1120.00m,
            1, 200.00m, 1, 120.00m,
            680.00m, 60.00m, 60.00m, 0m, 800.00m);

        var bytes = PurchaseSummaryAggregator.ExportToUtf8Bytes([row]);
        var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        Assert.False(hasBom);

        var csv = PurchaseSummaryAggregator.ExportToCsv([row]);
        Assert.StartsWith("Period,SupplierName,SupplierGstin,PurchaseBillCount,GrossTaxable", csv);
        Assert.Contains("ReturnNoteCount,ReturnTotal,ExpiryNoteCount,ExpiryTotal,NetTaxable", csv);
        Assert.Contains("\"'=Bad, \"\"Supplier\"\"\"", csv);
        Assert.Contains("800.00", csv);
    }
}
