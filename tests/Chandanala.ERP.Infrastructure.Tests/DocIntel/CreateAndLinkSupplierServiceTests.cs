using Chandanala.ERP.Application.Abstractions.Services;
using Chandanala.ERP.Application.DocIntel.Suppliers;
using Chandanala.ERP.Application.DocIntel.Validation;
using Chandanala.ERP.Infrastructure.Persistence.DocIntel;

namespace Chandanala.ERP.Infrastructure.Tests.DocIntel;

public sealed class CreateAndLinkSupplierServiceTests
{
    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset FixedUtc = new(2027, 1, 2, 12, 0, 0, TimeSpan.Zero);
    private static readonly string ValidGstin = "37AAAAA0000A1Z" + GstinValidator.ComputeCheckCharacter("37AAAAA0000A1Z");

    [Fact]
    public async Task ExecuteAsync_ValidAdminRequest_CreatesLinksAuditsAndNormalizesBlankToNull()
    {
        var store = new FakeStore();
        var proposalId = Guid.NewGuid();
        var handler = new CreateAndLinkSupplierCommandHandler(
            new FixedTenantContext(TenantA),
            new FixedActorAccessor(new SupplierActorContext(Guid.NewGuid(), "admin", "Admin")),
            store,
            new FixedTimeProvider(FixedUtc));

        var result = await handler.ExecuteAsync(new CreateAndLinkSupplierCommand(
            ProposalId: proposalId,
            Name: "  New Pharma Distributors  ",
            Gstin: ValidGstin.ToLowerInvariant(),
            DrugLicenseNo: "   ",
            Phone: ""));

        Assert.Equal(CreateAndLinkSupplierStatus.CreatedAndLinked, result.Status);
        Assert.NotNull(result.SupplierId);
        Assert.Equal(ValidGstin, result.NormalizedGstin);
        Assert.Equal("37", result.StateCode);
        Assert.Null(store.LastDrugLicense);
        Assert.Null(store.LastPhone);
        Assert.True(store.AuditWritten);
        Assert.Equal(proposalId, store.LinkedProposalId);
    }

    [Fact]
    public async Task ExecuteAsync_DuplicateGstin_ReturnsConflictWithLinkExistingOption()
    {
        var existingId = Guid.NewGuid();
        var store = new FakeStore
        {
            ExistingByGstin = new SupplierLookupItem(existingId, "SUP-001", "Existing Pharma", ValidGstin, null, null)
        };
        var handler = new CreateAndLinkSupplierCommandHandler(
            new FixedTenantContext(TenantA),
            new FixedActorAccessor(new SupplierActorContext(Guid.NewGuid(), "pharm", "Pharmacist")),
            store,
            new FixedTimeProvider(FixedUtc));

        var result = await handler.ExecuteAsync(new CreateAndLinkSupplierCommand(
            Guid.NewGuid(), "Dup Pharma", ValidGstin));

        Assert.Equal(CreateAndLinkSupplierStatus.DuplicateGstinConflict, result.Status);
        Assert.Equal(existingId, result.SupplierId);
        Assert.Equal("Existing Pharma", result.ExistingSupplierName);
        Assert.False(store.AuditWritten);
    }

    [Fact]
    public async Task ExecuteAsync_CashierRole_IsDeniedServerSide()
    {
        var store = new FakeStore();
        var handler = new CreateAndLinkSupplierCommandHandler(
            new FixedTenantContext(TenantA),
            new FixedActorAccessor(new SupplierActorContext(Guid.NewGuid(), "cashier", "Cashier")),
            store,
            new FixedTimeProvider(FixedUtc));

        var result = await handler.ExecuteAsync(new CreateAndLinkSupplierCommand(
            Guid.NewGuid(), "Cashier Attempt", ValidGstin));

        Assert.Equal(CreateAndLinkSupplierStatus.Forbidden, result.Status);
        Assert.False(store.AuditWritten);
    }

    private sealed class FixedTenantContext(Guid tenantId) : ITenantContext
    {
        public Guid? CurrentTenantId => tenantId;
        public bool HasTenant => tenantId != Guid.Empty;
        public void SetTenant(Guid id) => throw new NotSupportedException();
        public void Clear() => throw new NotSupportedException();
    }

    private sealed class FixedActorAccessor(SupplierActorContext actor) : ISupplierLinkActorAccessor
    {
        public Task<SupplierActorContext> GetCurrentActorAsync(CancellationToken ct = default) => Task.FromResult(actor);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeStore : ICreateAndLinkSupplierStore
    {
        public SupplierLookupItem? ExistingByGstin { get; set; }
        public string? LastDrugLicense { get; private set; } = "NOT_SET";
        public string? LastPhone { get; private set; } = "NOT_SET";
        public Guid? LinkedProposalId { get; private set; }
        public bool AuditWritten { get; private set; }

        public Task<SupplierLookupItem?> FindByGstinAsync(string normalizedGstin, CancellationToken ct = default)
            => Task.FromResult(ExistingByGstin);

        public Task<SupplierLookupItem?> FindByIdAsync(Guid supplierId, CancellationToken ct = default)
            => Task.FromResult(ExistingByGstin?.Id == supplierId ? ExistingByGstin : null);

        public Task<IReadOnlyList<SupplierLookupItem>> SearchAsync(string? query, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<SupplierLookupItem>>([]);

        public Task<(bool ProposalFound, Guid SupplierId, string SupplierCode)> CreateSupplierLinkAndAuditAsync(
            Guid tenantId, Guid proposalId, string supplierName, string normalizedGstin,
            string? drugLicenseNo, string? phone, SupplierActorContext actor, DateTimeOffset utcNow,
            CancellationToken ct = default)
        {
            LastDrugLicense = drugLicenseNo;
            LastPhone = phone;
            LinkedProposalId = proposalId;
            AuditWritten = true;
            return Task.FromResult((true, Guid.NewGuid(), "SUP-OCR-TEST1234"));
        }

        public Task<(bool ProposalFound, SupplierLookupItem? Supplier)> LinkExistingAndAuditAsync(
            Guid tenantId, Guid proposalId, Guid existingSupplierId, SupplierActorContext actor,
            DateTimeOffset utcNow, CancellationToken ct = default)
        {
            LinkedProposalId = proposalId;
            AuditWritten = true;
            return Task.FromResult((true, ExistingByGstin));
        }
    }
}
