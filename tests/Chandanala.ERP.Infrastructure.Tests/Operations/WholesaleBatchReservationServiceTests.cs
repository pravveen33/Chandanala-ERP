using Chandanala.ERP.Application.Operations.Sales;
using Chandanala.ERP.Infrastructure.Persistence.Operations;
using Microsoft.Extensions.DependencyInjection;

namespace Chandanala.ERP.Infrastructure.Tests.Operations;

public sealed class WholesaleBatchReservationServiceTests
{
    private static readonly DateTime Expiry = new(2027, 1, 2, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ValidateRequest_EmptyTenantId_ReturnsTenantRequired()
    {
        var request = new ReserveBatchRequest(
            TenantId: Guid.Empty,
            BatchId: Guid.NewGuid(),
            Quantity: 2,
            ReferenceType: "WholesaleOrder",
            ReferenceId: "DRF-1001",
            ExpiresAtUtc: Expiry);

        Assert.Equal(
            WholesaleBatchReservationBlockReasons.TenantRequired,
            WholesaleBatchReservationService.ValidateRequest(request));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ValidateRequest_NonPositiveQuantity_ReturnsInvalidRequest(int quantity)
    {
        var request = new ReserveBatchRequest(
            TenantId: Guid.NewGuid(),
            BatchId: Guid.NewGuid(),
            Quantity: quantity,
            ReferenceType: "WholesaleOrder",
            ReferenceId: "DRF-1001",
            ExpiresAtUtc: Expiry);

        Assert.Equal(
            WholesaleBatchReservationBlockReasons.InvalidReservationRequest,
            WholesaleBatchReservationService.ValidateRequest(request));
    }

    [Fact]
    public void ValidateRequest_ValidRequest_ReturnsNull()
    {
        var request = new ReserveBatchRequest(
            TenantId: Guid.NewGuid(),
            BatchId: Guid.NewGuid(),
            Quantity: 3,
            ReferenceType: "WholesaleOrder",
            ReferenceId: "DRF-1001",
            ExpiresAtUtc: Expiry);

        Assert.Null(WholesaleBatchReservationService.ValidateRequest(request));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(-1, false)]
    public void ShouldCommit_OnlyWhenExactlyOneRowAffected(int affectedRows, bool expected)
    {
        Assert.Equal(expected, WholesaleBatchReservationService.ShouldCommit(affectedRows));
    }

    [Fact]
    public void SqlContract_EnforcesLocalTenantContextAndAtomicAvailabilityGuard()
    {
        Assert.Contains("set_config('app.tenant_id', @tenant_id, true)", WholesaleBatchReservationService.SetTenantConfigSql);
        Assert.Contains("UPDATE operations.batches", WholesaleBatchReservationService.AtomicReserveBatchSql);
        Assert.Contains("\"ReservedQuantity\" = \"ReservedQuantity\" + @reserve_qty", WholesaleBatchReservationService.AtomicReserveBatchSql);
        Assert.Contains("\"IsActive\" = TRUE", WholesaleBatchReservationService.AtomicReserveBatchSql);
        Assert.Contains("\"Status\" = 'Active'", WholesaleBatchReservationService.AtomicReserveBatchSql);
        Assert.Contains("(\"QuantityAvailable\" - \"ReservedQuantity\") >= @reserve_qty", WholesaleBatchReservationService.AtomicReserveBatchSql);
    }

    [Fact]
    public void AddInfrastructure_RegistersWholesaleBatchReservationServiceAsScoped()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure();

        var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(IWholesaleBatchReservationService));

        Assert.NotNull(descriptor);
        Assert.Equal(typeof(WholesaleBatchReservationService), descriptor!.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }
}
