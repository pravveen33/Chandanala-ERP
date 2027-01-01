using Chandanala.ERP.Infrastructure.Persistence.Tenancy;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Chandanala.ERP.Web.Auth;

/// <summary>
/// Binds the circuit-scoped <see cref="TenantContext"/> from <see cref="AuthenticationStateProvider"/>
/// so interactive Blazor Server events and <c>IDbContextFactory&lt;T&gt;</c> callers see the
/// authenticated <c>tenant_id</c> claim without relying on a live <see cref="HttpContext"/>.
/// </summary>
public sealed class TenantContextCircuitHandler : CircuitHandler, IDisposable
{
    private readonly AuthenticationStateProvider _authStateProvider;
    private readonly TenantContext _tenantContext;
    private readonly ILogger<TenantContextCircuitHandler> _logger;
    private bool _subscribed;

    public TenantContextCircuitHandler(
        AuthenticationStateProvider authStateProvider,
        TenantContext tenantContext,
        ILogger<TenantContextCircuitHandler> logger)
    {
        _authStateProvider = authStateProvider ?? throw new ArgumentNullException(nameof(authStateProvider));
        _tenantContext = tenantContext ?? throw new ArgumentNullException(nameof(tenantContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public override async Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        EnsureSubscribed();
        await SyncFromAuthenticationStateAsync().ConfigureAwait(false);
    }

    public override async Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        EnsureSubscribed();
        await SyncFromAuthenticationStateAsync().ConfigureAwait(false);
    }

    public override Task OnCircuitClosedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        _tenantContext.Clear();
        Unsubscribe();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        Unsubscribe();
    }

    private void EnsureSubscribed()
    {
        if (_subscribed)
        {
            return;
        }

        _authStateProvider.AuthenticationStateChanged += OnAuthenticationStateChanged;
        _subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!_subscribed)
        {
            return;
        }

        _authStateProvider.AuthenticationStateChanged -= OnAuthenticationStateChanged;
        _subscribed = false;
    }

    private void OnAuthenticationStateChanged(Task<AuthenticationState> task)
    {
        _ = UpdateFromAuthenticationStateTaskAsync(task);
    }

    private async Task SyncFromAuthenticationStateAsync()
    {
        try
        {
            var state = await _authStateProvider.GetAuthenticationStateAsync().ConfigureAwait(false);
            TenantClaimResolver.BindTenantFromPrincipal(_tenantContext, state.User);
        }
        catch (Exception ex)
        {
            _tenantContext.Clear();
            _logger.LogWarning(ex, "Failed to resolve tenant_id from Blazor authentication state; failing closed.");
        }
    }

    private async Task UpdateFromAuthenticationStateTaskAsync(Task<AuthenticationState> task)
    {
        try
        {
            var state = await task.ConfigureAwait(false);
            TenantClaimResolver.BindTenantFromPrincipal(_tenantContext, state.User);
        }
        catch (Exception ex)
        {
            _tenantContext.Clear();
            _logger.LogWarning(ex, "Failed to refresh tenant_id after authentication state change; failing closed.");
        }
    }
}
