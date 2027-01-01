using Chandanala.ERP.Application.Finance.Services;
using Chandanala.ERP.Infrastructure;
using Chandanala.ERP.Infrastructure.Persistence.Finance;
using Microsoft.Extensions.DependencyInjection;

namespace Chandanala.ERP.Web.Tests.Finance;

public sealed class WholesaleReceivablesAgingTableTests
{
    private static WholesaleReceivablesAgingRowDto BuildSampleRow(
        bool? isOnHold = true,
        bool? isCreditBlocked = true) =>
        new(
            CustomerId: Guid.NewGuid(),
            CustomerCode: "WS-001",
            CustomerName: "Sri Balaji Pharma Distributors",
            CreditLimit: 50000m,
            PaymentTermsDays: 30,
            OpenInvoiceCount: 3,
            TotalReceivable: 62000m,
            BucketCurrent: 12000m,
            Bucket0To30: 20000m,
            Bucket31To60: 15000m,
            Bucket61To90: 10000m,
            Bucket90Plus: 5000m,
            OldestDueDate: new DateOnly(2026, 9, 15),
            MaxDaysOverdue: 108,
            IsOnHold: isOnHold,
            IsCreditBlocked: isCreditBlocked);

    [Fact]
    public void ApplyRoleRedaction_Admin_PreservesHoldAndCreditBlockedFlags()
    {
        var input = new[] { BuildSampleRow(isOnHold: true, isCreditBlocked: true) };

        var projected = WholesaleReceivablesAgingProjector.ApplyRoleRedaction(input, isAdmin: true);

        Assert.Single(projected);
        Assert.True(projected[0].IsOnHold);
        Assert.True(projected[0].IsCreditBlocked);
    }

    [Fact]
    public void ApplyRoleRedaction_NonAdmin_RedactsHoldAndCreditBlockedToNull()
    {
        var input = new[]
        {
            BuildSampleRow(isOnHold: true, isCreditBlocked: true),
            BuildSampleRow(isOnHold: false, isCreditBlocked: false)
        };

        var projected = WholesaleReceivablesAgingProjector.ApplyRoleRedaction(input, isAdmin: false);

        Assert.Equal(2, projected.Count);
        Assert.All(projected, row =>
        {
            Assert.Null(row.IsOnHold);
            Assert.Null(row.IsCreditBlocked);
            Assert.Equal("WS-001", row.CustomerCode);
            Assert.Equal(62000m, row.TotalReceivable);
        });
    }

    [Fact]
    public void ApplyRoleRedaction_NullOrEmpty_ReturnsEmptyList()
    {
        Assert.Empty(WholesaleReceivablesAgingProjector.ApplyRoleRedaction(null, isAdmin: true));
        Assert.Empty(WholesaleReceivablesAgingProjector.ApplyRoleRedaction([], isAdmin: false));
    }

    [Fact]
    public void SqlContract_SetsTenantContextAndQueriesAgingView()
    {
        Assert.Contains("set_config('app.tenant_id', @tenant_id, true)", WholesaleReceivablesAgingQueryService.SetTenantConfigSql);
        Assert.Contains("FROM analytics.v_wholesale_receivables_aging", WholesaleReceivablesAgingQueryService.SelectAgingViewSql);
    }

    [Fact]
    public void AddInfrastructure_RegistersAgingQueryServiceAsScoped()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure();

        var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(IWholesaleReceivablesAgingQueryService));

        Assert.NotNull(descriptor);
        Assert.Equal(typeof(WholesaleReceivablesAgingQueryService), descriptor!.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }
}
