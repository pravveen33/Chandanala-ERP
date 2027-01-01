using System.Security.Claims;
using Chandanala.ERP.Application.Abstractions.Services;
using Chandanala.ERP.Infrastructure.Persistence.Tenancy;
using Chandanala.ERP.Web.Auth;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Chandanala.ERP.Web.Tests.Auth;

public sealed class TenantClaimResolverTests
{
    [Fact]
    public void BindTenantFromPrincipal_WhenAuthenticatedWithValidClaim_PopulatesTenantContext()
    {
        var tenantId = Guid.Parse("2f8f4566-e162-45e5-a6ec-59f6d39dab3f");
        var principal = CreatePrincipal(isAuthenticated: true, tenantClaimValue: tenantId.ToString("D"));
        var tenantContext = new TenantContext();

        TenantClaimResolver.BindTenantFromPrincipal(tenantContext, principal);

        Assert.Equal(tenantId, tenantContext.CurrentTenantId);
    }

    [Fact]
    public void BindTenantFromPrincipal_WhenUnauthenticatedEvenWithClaim_LeavesTenantContextUnset()
    {
        var tenantId = Guid.Parse("2f8f4566-e162-45e5-a6ec-59f6d39dab3f");
        var principal = CreatePrincipal(isAuthenticated: false, tenantClaimValue: tenantId.ToString("D"));
        var tenantContext = new TenantContext();
        tenantContext.SetTenant(Guid.NewGuid()); // ensure prior state is cleared

        TenantClaimResolver.BindTenantFromPrincipal(tenantContext, principal);

        Assert.Null(tenantContext.CurrentTenantId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void BindTenantFromPrincipal_WhenMissingOrInvalidClaim_LeavesTenantContextUnset(string? rawClaim)
    {
        var principal = CreatePrincipal(isAuthenticated: true, tenantClaimValue: rawClaim);
        var tenantContext = new TenantContext();
        tenantContext.SetTenant(Guid.NewGuid()); // ensure prior state is cleared

        TenantClaimResolver.BindTenantFromPrincipal(tenantContext, principal);

        Assert.Null(tenantContext.CurrentTenantId);
    }

    [Fact]
    public async Task TenantContextMiddleware_BindsDuringRequestAndClearsOnExit()
    {
        var tenantId = Guid.Parse("2f8f4566-e162-45e5-a6ec-59f6d39dab3f");
        var httpContext = new DefaultHttpContext
        {
            User = CreatePrincipal(isAuthenticated: true, tenantClaimValue: tenantId.ToString("D"))
        };
        var tenantContext = new TenantContext();
        Guid? observedDuringRequest = null;

        var middleware = new TenantContextMiddleware(_ =>
        {
            observedDuringRequest = tenantContext.CurrentTenantId;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(httpContext, tenantContext);

        Assert.Equal(tenantId, observedDuringRequest);
        Assert.Null(tenantContext.CurrentTenantId);
    }

    [Fact]
    public async Task ScopedIsolation_ConcurrentAndSequentialScopes_DoNotBleedAcrossTenants()
    {
        var tenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var tenantB = Guid.Parse("22222222-2222-2222-2222-222222222222");

        var services = new ServiceCollection();
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());

        await using var provider = services.BuildServiceProvider();

        // Concurrent scopes for Tenant A, Tenant B, and anonymous
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var taskA = Task.Run(async () =>
        {
            using var scope = provider.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<TenantContext>();
            var reader = scope.ServiceProvider.GetRequiredService<ITenantContext>();
            TenantClaimResolver.BindTenantFromPrincipal(ctx, CreatePrincipal(true, tenantA.ToString("D")));
            await gate.Task;
            return reader.CurrentTenantId;
        });

        var taskB = Task.Run(async () =>
        {
            using var scope = provider.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<TenantContext>();
            var reader = scope.ServiceProvider.GetRequiredService<ITenantContext>();
            TenantClaimResolver.BindTenantFromPrincipal(ctx, CreatePrincipal(true, tenantB.ToString("D")));
            await gate.Task;
            return reader.CurrentTenantId;
        });

        var taskAnon = Task.Run(async () =>
        {
            using var scope = provider.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<TenantContext>();
            var reader = scope.ServiceProvider.GetRequiredService<ITenantContext>();
            TenantClaimResolver.BindTenantFromPrincipal(ctx, CreatePrincipal(false, tenantA.ToString("D")));
            await gate.Task;
            return reader.CurrentTenantId;
        });

        gate.SetResult();
        var results = await Task.WhenAll(taskA, taskB, taskAnon);

        Assert.Equal(tenantA, results[0]);
        Assert.Equal(tenantB, results[1]);
        Assert.Null(results[2]);

        // Sequential scope after Tenant A and Tenant B must start unset (fail-closed)
        using var nextScope = provider.CreateScope();
        Assert.Null(nextScope.ServiceProvider.GetRequiredService<ITenantContext>().CurrentTenantId);
    }

    private static ClaimsPrincipal CreatePrincipal(bool isAuthenticated, string? tenantClaimValue)
    {
        var claims = new List<Claim>();
        if (tenantClaimValue is not null)
        {
            claims.Add(new Claim(AuthPolicy.TenantIdClaimType, tenantClaimValue));
        }

        var identity = isAuthenticated
            ? new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)
            : new ClaimsIdentity(claims);

        return new ClaimsPrincipal(identity);
    }
}
