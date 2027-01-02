using Chandanala.ERP.Application.Core.Settings;
using Chandanala.ERP.Domain.Core;
using Chandanala.ERP.Infrastructure.Persistence.Core;
using Chandanala.ERP.Infrastructure.Persistence.Tenancy;

namespace Chandanala.ERP.Infrastructure.Tests.Core;

public sealed class StoreSettingsServiceTests
{
    private static readonly DateTimeOffset FixedUtc = new(2027, 1, 2, 5, 0, 0, TimeSpan.Zero);
    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task GetCurrent_WhenRowMissing_ReturnsFailClosedDefaultWithoutThrowing()
    {
        var tenantCtx = new TenantContext();
        tenantCtx.SetTenant(TenantA);
        var store = new FakeAtomicStore();
        var service = new StoreSettingsService(
            tenantCtx,
            new FakeActorAccessor(new StoreSettingsActorContext(Guid.NewGuid(), "cashier", "Cashier")),
            store,
            new FixedTimeProvider(FixedUtc));

        var snapshot = await service.GetCurrentAsync();

        Assert.Equal(TenantA, snapshot.TenantId);
        Assert.False(snapshot.AllowQuickAddEnabled);
        Assert.True(snapshot.IsDefaultFallback);
        Assert.Null(snapshot.UpdatedAtUtc);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Pharmacist")]
    public async Task SetQuickAddEnabled_WhenRoleIsAdminOrPharmacist_UpsertsSettingAndWritesAuditLogAtomically(string role)
    {
        var tenantCtx = new TenantContext();
        tenantCtx.SetTenant(TenantA);
        var actorId = Guid.NewGuid();
        var store = new FakeAtomicStore();
        var service = new StoreSettingsService(
            tenantCtx,
            new FakeActorAccessor(new StoreSettingsActorContext(actorId, role.ToLowerInvariant(), role)),
            store,
            new FixedTimeProvider(FixedUtc));

        var result = await service.SetQuickAddEnabledAsync(new UpdateQuickAddToggleCommand(true, "Peak hours"));

        Assert.Equal(TenantA, result.TenantId);
        Assert.True(result.AllowQuickAddEnabled);
        Assert.False(result.IsDefaultFallback);
        Assert.Equal(role, result.UpdatedByRole);
        Assert.Equal(actorId, result.UpdatedByUserId);
        Assert.Single(store.AuditLogs);
        Assert.Contains($"tenant={TenantA:D}", store.AuditLogs[0]);
        Assert.Contains($"role={role}", store.AuditLogs[0]);
        Assert.Contains("default(false)->True", store.AuditLogs[0]);
        Assert.Contains("Peak hours", store.AuditLogs[0]);
    }

    [Theory]
    [InlineData("Cashier")]
    [InlineData("Viewer")]
    [InlineData(null)]
    [InlineData("")]
    public async Task SetQuickAddEnabled_WhenRoleIsCashier_RejectsWithForbiddenAndWritesNothing(string? role)
    {
        var tenantCtx = new TenantContext();
        tenantCtx.SetTenant(TenantA);
        var store = new FakeAtomicStore();
        var service = new StoreSettingsService(
            tenantCtx,
            new FakeActorAccessor(new StoreSettingsActorContext(Guid.NewGuid(), "user", role)),
            store,
            new FixedTimeProvider(FixedUtc));

        await Assert.ThrowsAsync<StoreSettingsForbiddenException>(() =>
            service.SetQuickAddEnabledAsync(new UpdateQuickAddToggleCommand(true)));

        Assert.Empty(store.Rows);
        Assert.Empty(store.AuditLogs);
    }

    [Fact]
    public async Task SetQuickAddEnabled_DerivesTenantIdStrictlyFromContext_CannotSpoofCrossTenant()
    {
        var tenantCtx = new TenantContext();
        var store = new FakeAtomicStore();
        var service = new StoreSettingsService(
            tenantCtx,
            new FakeActorAccessor(new StoreSettingsActorContext(Guid.NewGuid(), "admin", "Admin")),
            store,
            new FixedTimeProvider(FixedUtc));

        // Unset tenant context fails closed
        await Assert.ThrowsAsync<StoreSettingsForbiddenException>(() =>
            service.SetQuickAddEnabledAsync(new UpdateQuickAddToggleCommand(true)));
        Assert.Empty(store.Rows);

        // Tenant A cannot write into Tenant B (command has no TenantId property)
        tenantCtx.SetTenant(TenantA);
        await service.SetQuickAddEnabledAsync(new UpdateQuickAddToggleCommand(true));
        Assert.True(store.Rows.ContainsKey(TenantA));
        Assert.False(store.Rows.ContainsKey(TenantB));
        Assert.Null(typeof(UpdateQuickAddToggleCommand).GetProperty("TenantId"));
    }

    [Fact]
    public async Task SetQuickAddEnabled_WhenAuditWriteFails_RollsBackStoreSetting()
    {
        var tenantCtx = new TenantContext();
        tenantCtx.SetTenant(TenantA);
        var store = new FakeAtomicStore { FailAuditWrite = true };
        var service = new StoreSettingsService(
            tenantCtx,
            new FakeActorAccessor(new StoreSettingsActorContext(Guid.NewGuid(), "admin", "Admin")),
            store,
            new FixedTimeProvider(FixedUtc));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SetQuickAddEnabledAsync(new UpdateQuickAddToggleCommand(true)));

        Assert.Empty(store.Rows);
        Assert.Empty(store.AuditLogs);
    }

    [Fact]
    public void BuildAuditDetails_SanitizesNewlinesAndClampsReasonTo200Chars()
    {
        var actor = new StoreSettingsActorContext(Guid.NewGuid(), "admin", "Admin");
        var rawReason = "Line1\r\nLine2\n" + new string('X', 250);

        var details = StoreSettingsService.BuildAuditDetails(TenantA, actor, false, true, rawReason, FixedUtc);

        Assert.DoesNotContain("\r", details);
        Assert.DoesNotContain("\n", details);
        var marker = "; reason=";
        var reasonPart = details[(details.IndexOf(marker, StringComparison.Ordinal) + marker.Length)..];
        Assert.Equal(StoreSettingsService.MaxAuditReasonLength, reasonPart.Length);
        Assert.StartsWith("Line1  Line2 X", reasonPart, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SetQuickAddEnabled_UsesPreviousValueLoadedInsideUpsertWithAuditAsync()
    {
        var tenantCtx = new TenantContext();
        tenantCtx.SetTenant(TenantA);
        var actorId = Guid.NewGuid();
        var store = new FakeAtomicStore();
        store.Rows[TenantA] = StoreSettings.Create(TenantA, true, actorId, "Admin", FixedUtc);

        var service = new StoreSettingsService(
            tenantCtx,
            new FakeActorAccessor(new StoreSettingsActorContext(actorId, "pharm", "Pharmacist")),
            store,
            new FixedTimeProvider(FixedUtc));

        await service.SetQuickAddEnabledAsync(new UpdateQuickAddToggleCommand(false, "Closing"));

        Assert.Equal(0, store.GetByTenantIdCalls);
        var audit = Assert.Single(store.AuditLogs);
        Assert.Contains("allow_quick_add=True->False", audit);
    }

    private sealed class FakeActorAccessor(StoreSettingsActorContext actor) : IStoreSettingsActorAccessor
    {
        public Task<StoreSettingsActorContext> GetCurrentActorAsync(CancellationToken ct = default)
            => Task.FromResult(actor);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeAtomicStore : IStoreSettingsAtomicStore
    {
        public Dictionary<Guid, StoreSettings> Rows { get; } = [];
        public List<string> AuditLogs { get; } = [];
        public bool FailAuditWrite { get; set; }
        public int GetByTenantIdCalls { get; private set; }

        public Task<StoreSettings?> GetByTenantIdAsync(Guid tenantId, CancellationToken ct = default)
        {
            GetByTenantIdCalls++;
            return Task.FromResult(Rows.GetValueOrDefault(tenantId));
        }

        public Task<StoreSettings> UpsertWithAuditAsync(
            Guid tenantId,
            bool newEnabled,
            StoreSettingsActorContext actor,
            string? reason,
            DateTimeOffset utcNow,
            CancellationToken ct = default)
        {
            var hadPrevious = Rows.TryGetValue(tenantId, out var prev);
            bool? previousValue = hadPrevious ? prev!.AllowQuickAddEnabled : null;
            var updated = StoreSettings.Create(tenantId, newEnabled, actor.UserId, actor.Role, utcNow);
            Rows[tenantId] = updated;

            try
            {
                if (FailAuditWrite)
                {
                    throw new InvalidOperationException("Simulated audit log failure.");
                }

                AuditLogs.Add(StoreSettingsService.BuildAuditDetails(tenantId, actor, previousValue, newEnabled, reason, utcNow));
                return Task.FromResult(updated);
            }
            catch
            {
                // Roll back simulated transaction
                if (hadPrevious && previousValue.HasValue)
                {
                    Rows[tenantId] = StoreSettings.Create(tenantId, previousValue.Value, prev?.UpdatedByUserId, prev?.UpdatedByRole, prev!.UpdatedAtUtc);
                }
                else
                {
                    Rows.Remove(tenantId);
                }

                throw;
            }
        }
    }
}
