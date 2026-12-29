using System.Security.Claims;
using System.Text;
using Chandanala.ERP.Application.Mdm;
using Chandanala.ERP.Domain.Mdm;

namespace Chandanala.ERP.Application.Tests.Mdm;

public sealed class ErpMergeDryRunServiceTests
{
    private static readonly DateTimeOffset FixedUtc = new(2026, 12, 29, 4, 30, 0, TimeSpan.Zero);

    [Fact]
    public void MargErpProfile_MapsAliasesToCanonicalNormalizedHeaders()
    {
        var profile = ErpMergeProfileRegistry.Get(LegacyErpSourceType.MargErp);
        var raw = new[] { "ITEM_NAME", "BATCH_NO", "EXP_DT", "HSN_CODE", "MRP", "P_RATE", "QTY", "PARTY_CODE", "GST_NO" };

        var map = profile.NormalizeHeaders("marg_stock.csv", raw);

        Assert.Equal("ProductName", map["ITEM_NAME"]);
        Assert.Equal("BatchNumber", map["BATCH_NO"]);
        Assert.Equal("ExpiryDate", map["EXP_DT"]);
        Assert.Equal("HsnCode", map["HSN_CODE"]);
        Assert.Equal("Mrp", map["MRP"]);
        Assert.Equal("Ptr", map["P_RATE"]);
        Assert.Equal("Quantity", map["QTY"]);
        Assert.Equal("SupplierCode", map["PARTY_CODE"]);
        Assert.Equal("Gstin", map["GST_NO"]);
    }

    [Fact]
    public void ProfitMakerProfile_MapsAliasesToCanonicalNormalizedHeaders()
    {
        var profile = ErpMergeProfileRegistry.Get(LegacyErpSourceType.ProfitMaker);
        var raw = new[] { "ItemName", "LotNo", "ExpDate", "HSN", "MaxRetailPrice", "TradeRate", "StockQty", "VendorCode", "GSTNo" };

        var map = profile.NormalizeHeaders("pm_export.csv", raw);

        Assert.Equal("ProductName", map["ItemName"]);
        Assert.Equal("BatchNumber", map["LotNo"]);
        Assert.Equal("ExpiryDate", map["ExpDate"]);
        Assert.Equal("HsnCode", map["HSN"]);
        Assert.Equal("Mrp", map["MaxRetailPrice"]);
        Assert.Equal("Ptr", map["TradeRate"]);
        Assert.Equal("Quantity", map["StockQty"]);
        Assert.Equal("SupplierCode", map["VendorCode"]);
        Assert.Equal("Gstin", map["GSTNo"]);
    }

    [Fact]
    public void RunDryRun_RepeatedSameBatch_IsIdempotentAndEmitsExceptionsWithoutHaltingValidRows()
    {
        var csv =
            "ITEM_NAME,ITEM_CODE,BATCH_NO,QTY,PARTY_CODE\n" +
            "Dolo 650,D650,B10,15,SUP1\n" +
            ",,B11,5,SUP1\n" + // Missing product name & code -> EXC-MISSING-PRODUCT-NAME
            "Pan 40,P40,B12,BADQTY,SUP1\n"; // Non-numeric qty -> EXC-INVALID-QTY

        var bytes = Encoding.UTF8.GetBytes(csv);
        var store = new InMemoryMdmIngestionStateStore();
        var service = new ErpMergeDryRunService(store);
        var admin = CreateUser("Admin");
        var req = new ErpMergeDryRunRequest(LegacyErpSourceType.MargErp, "marg_batch.csv", bytes, "FY2026-27", FixedUtc);

        var first = service.RunDryRun(req, admin);
        Assert.True(first.IsDryRun);
        Assert.Equal(3, first.TotalProcessed);
        Assert.Equal(1, first.MatchedCount);
        Assert.Equal(2, first.MismatchedCount);
        Assert.Equal(0, first.SkippedDuplicateCount);
        Assert.Contains(first.Exceptions, e => e.ExceptionCode == "EXC-MISSING-PRODUCT-NAME" && e.Status == ExternalReferenceStatus.PendingReview);
        Assert.Contains(first.Exceptions, e => e.ExceptionCode == "EXC-INVALID-QTY" && e.Severity == ReconciliationExceptionSeverity.Error);

        var refCountAfterFirst = store.GetExternalReferences().Count;
        var excCountAfterFirst = store.GetExceptions().Count;

        var second = service.RunDryRun(req, admin);
        Assert.Equal(first.BatchId, second.BatchId);
        Assert.True(second.IsDryRun);
        Assert.Equal(0, second.MatchedCount);
        Assert.Equal(0, second.MismatchedCount);
        Assert.Equal(refCountAfterFirst, store.GetExternalReferences().Count);
        Assert.Equal(excCountAfterFirst, store.GetExceptions().Count);
        Assert.True(second.SkippedDuplicateCount >= refCountAfterFirst + excCountAfterFirst - 1);
    }

    [Fact]
    public void RunDryRun_UnauthorizedOrUnauthenticatedUser_ThrowsUnauthorizedAccessException()
    {
        var store = new InMemoryMdmIngestionStateStore();
        var service = new ErpMergeDryRunService(store);
        var req = new ErpMergeDryRunRequest(
            LegacyErpSourceType.GenericCsv,
            "export.csv",
            Encoding.UTF8.GetBytes("ProductName,Quantity\nDolo 650,10\n"));

        var billingOperator = CreateUser("Billing Operator");
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity());

        Assert.False(service.IsAuthorized(billingOperator));
        Assert.False(service.IsAuthorized(anonymous));
        Assert.Throws<UnauthorizedAccessException>(() => service.RunDryRun(req, billingOperator));
        Assert.Throws<UnauthorizedAccessException>(() => service.RunDryRun(req, anonymous));
        Assert.Empty(store.GetExternalReferences());
        Assert.Empty(store.GetExceptions());
    }

    private static ClaimsPrincipal CreateUser(string role) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Name, "test-operator"),
                new Claim(ClaimTypes.Role, role)
            ],
            authenticationType: "TestAuth"));
}
