using Chandanala.ERP.Application;
using Chandanala.ERP.Application.Compliance.Gst;
using Chandanala.ERP.Infrastructure;
using Chandanala.ERP.Infrastructure.Compliance.Gst;
using Chandanala.ERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chandanala.ERP.Infrastructure.Tests.Compliance.Gst;

public sealed class Gstr1ReportServiceTests
{
    private const string DummyConnectionString =
        "Host=localhost;Database=chandanala_test;Username=test;Password=test";

    [Fact]
    public void DependencyInjection_ResolvesGstr1ReportServiceAsScoped()
    {
        var services = new ServiceCollection();
        services.AddDbContextFactory<CoreDbContext>(o => o.UseNpgsql(DummyConnectionString), ServiceLifetime.Scoped);
        services.AddDbContextFactory<OperationsDbContext>(o => o.UseNpgsql(DummyConnectionString), ServiceLifetime.Scoped);
        services.AddInfrastructure();
        services.AddApplication();

        var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(IGstr1ReportService));
        Assert.NotNull(descriptor);
        Assert.Equal(ServiceLifetime.Scoped, descriptor!.Lifetime);
        Assert.Equal(typeof(Gstr1ReportService), descriptor.ImplementationType);
    }

    [Theory]
    [InlineData(1999, 1)]
    [InlineData(2101, 1)]
    [InlineData(2026, 0)]
    [InlineData(2026, 13)]
    public void ResolveReturnMonth_RejectsInvalidYearOrMonth(int year, int month)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Gstr1ReportService.ResolveReturnMonth(new Gstr1PeriodRequest(year, month)));
    }

    [Fact]
    public void ResolveReturnMonth_NormalizesToFirstDayOfMonth()
    {
        var resolved = Gstr1ReportService.ResolveReturnMonth(new Gstr1PeriodRequest(2026, 12));
        Assert.Equal(new DateOnly(2026, 12, 1), resolved);
    }

    [Fact]
    public void Round2_UsesAwayFromZero()
    {
        Assert.Equal(100.01m, Gstr1ReportService.Round2(100.005m));
        Assert.Equal(2.51m, Gstr1ReportService.Round2(2.505m));
        Assert.Equal(-2.51m, Gstr1ReportService.Round2(-2.505m));
    }

    [Fact]
    public void SqlQueries_AreReadOnlyParameterized_AndMatchLiveAnalyticsViews()
    {
        string[] queries =
        [
            Gstr1ReportService.Table4Sql,
            Gstr1ReportService.Table7Sql,
            Gstr1ReportService.Table12Sql,
            Gstr1ReportService.Table13Sql
        ];

        string[] expectedViews =
        [
            "analytics.v_gstr1_table_4_b2b",
            "analytics.v_gstr1_table_7_b2cs",
            "analytics.v_gstr1_table_12_hsn",
            "analytics.v_gstr1_table_13_docs"
        ];

        for (var i = 0; i < queries.Length; i++)
        {
            var sql = queries[i];
            Assert.Contains(expectedViews[i], sql, StringComparison.Ordinal);
            Assert.Contains("@return_month", sql, StringComparison.Ordinal);
            Assert.Contains("ORDER BY", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("INSERT ", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE ", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE ", sql, StringComparison.OrdinalIgnoreCase);
        }
    }
}
