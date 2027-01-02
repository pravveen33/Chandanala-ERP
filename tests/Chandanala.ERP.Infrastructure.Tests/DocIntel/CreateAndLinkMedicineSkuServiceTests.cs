using Chandanala.ERP.Application.Abstractions.Services;
using Chandanala.ERP.Application.DocIntel.Medicines;
using Chandanala.ERP.Application.DocIntel.Suppliers;
using Chandanala.ERP.Application.DocIntel.Validation;
using Chandanala.ERP.Infrastructure.Persistence.DocIntel;

namespace Chandanala.ERP.Infrastructure.Tests.DocIntel;

public sealed class CreateAndLinkMedicineSkuServiceTests
{
    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset FixedUtc = new(2027, 1, 2, 13, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExecuteAsync_ValidAdminRequest_CreatesLinksAuditsAndNormalizesBlanksToNull()
    {
        var store = new FakeSkuStore();
        var proposalId = Guid.NewGuid();
        var handler = new CreateAndLinkMedicineSkuCommandHandler(
            new FixedTenantContext(TenantA),
            new FixedActorAccessor(new SupplierActorContext(Guid.NewGuid(), "admin", "Admin")),
            store,
            new FixedTimeProvider(FixedUtc));

        var result = await handler.ExecuteAsync(new CreateAndLinkMedicineSkuCommand(
            ProposalId: proposalId,
            LineIndex: 2,
            Name: "  Dolo 650 Strip  ",
            HsnCode: "300490",
            GstPercent: 12m,
            PackSize: 15,
            Mrp: 35.50m,
            DrugSchedule: "h1",
            ScheduleConfirmed: true,
            Manufacturer: "   ",
            GenericName: "",
            Barcode: null));

        Assert.Equal(CreateAndLinkMedicineSkuStatus.CreatedAndLinked, result.Status);
        Assert.Equal("H1", result.DrugSchedule);
        Assert.NotNull(result.MedicineId);
        Assert.True(store.AuditWritten);
        Assert.Equal(2, store.LinkedLineIndex);
        Assert.Null(store.LastValidated!.NormalizedManufacturer);
        Assert.Null(store.LastValidated.NormalizedGenericName);
        Assert.Null(store.LastValidated.NormalizedBarcode);
    }

    [Fact]
    public async Task ExecuteAsync_DuplicateSku_ReturnsConflict()
    {
        var existingId = Guid.NewGuid();
        var store = new FakeSkuStore
        {
            Duplicate = new MedicineSkuLookupItem(existingId, "MED-001", "Dolo 650 Strip", "300490", 12m, null)
        };
        var handler = new CreateAndLinkMedicineSkuCommandHandler(
            new FixedTenantContext(TenantA),
            new FixedActorAccessor(new SupplierActorContext(Guid.NewGuid(), "pharm", "Pharmacist")),
            store,
            new FixedTimeProvider(FixedUtc));

        var result = await handler.ExecuteAsync(new CreateAndLinkMedicineSkuCommand(
            Guid.NewGuid(), 0, "Dolo 650 Strip", "300490", 12m, 15, 35.50m, "None", true));

        Assert.Equal(CreateAndLinkMedicineSkuStatus.DuplicateSkuConflict, result.Status);
        Assert.Equal(existingId, result.MedicineId);
        Assert.False(store.AuditWritten);
    }

    [Fact]
    public async Task ExecuteAsync_CashierRole_IsDeniedServerSide()
    {
        var store = new FakeSkuStore();
        var handler = new CreateAndLinkMedicineSkuCommandHandler(
            new FixedTenantContext(TenantA),
            new FixedActorAccessor(new SupplierActorContext(Guid.NewGuid(), "cashier", "Cashier")),
            store,
            new FixedTimeProvider(FixedUtc));

        var result = await handler.ExecuteAsync(new CreateAndLinkMedicineSkuCommand(
            Guid.NewGuid(), 0, "Dolo 650", "300490", 12m, 15, 35m, "None", true));

        Assert.Equal(CreateAndLinkMedicineSkuStatus.Forbidden, result.Status);
        Assert.False(store.AuditWritten);
    }

    [Theory]
    [InlineData("None", MedicineClassificationLookup.ScheduleNoneName)]
    [InlineData("H", MedicineClassificationLookup.ScheduleHName)]
    [InlineData("H1", MedicineClassificationLookup.ScheduleH1Name)]
    [InlineData("X", MedicineClassificationLookup.ScheduleXName)]
    public void ResolveScheduleName_MapsToLiveSeededCatalogNames(string schedule, string expectedName)
    {
        Assert.Equal(expectedName, MedicineClassificationLookup.ResolveScheduleName(schedule));
    }

    [Fact]
    public async Task ExecuteAsync_WhenClassificationLookupMissing_FailsClosedWithActionableError()
    {
        var store = new FakeSkuStore
        {
            MissingLookupError = "Missing required catalog lookup(s): Manufacturer 'Unknown Labs' (create it in Master Data first)."
        };
        var handler = new CreateAndLinkMedicineSkuCommandHandler(
            new FixedTenantContext(TenantA),
            new FixedActorAccessor(new SupplierActorContext(Guid.NewGuid(), "admin", "Admin")),
            store,
            new FixedTimeProvider(FixedUtc));

        var result = await handler.ExecuteAsync(new CreateAndLinkMedicineSkuCommand(
            Guid.NewGuid(), 0, "Test Med", "300490", 12m, 10, 50m, "H1", true, Manufacturer: "Unknown Labs"));

        Assert.Equal(CreateAndLinkMedicineSkuStatus.ValidationFailed, result.Status);
        Assert.Contains("Missing required catalog lookup", result.Message);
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

    private sealed class FakeSkuStore : ICreateAndLinkMedicineSkuStore
    {
        public MedicineSkuLookupItem? Duplicate { get; set; }
        public string? MissingLookupError { get; set; }
        public MedicineSkuValidationResult? LastValidated { get; private set; }
        public int? LinkedLineIndex { get; private set; }
        public bool AuditWritten { get; private set; }

        public Task<MedicineSkuLookupItem?> FindDuplicateAsync(string normalizedName, string? normalizedBarcode, CancellationToken ct = default)
            => Task.FromResult(Duplicate);

        public Task<MedicineSkuLookupItem?> FindByIdAsync(Guid medicineId, CancellationToken ct = default)
            => Task.FromResult(Duplicate?.Id == medicineId ? Duplicate : null);

        public Task<IReadOnlyList<MedicineSkuLookupItem>> SearchAsync(string? query, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<MedicineSkuLookupItem>>([]);

        public Task<CreateSkuLinkResult> CreateSkuLinkAndAuditAsync(
            Guid tenantId, Guid proposalId, int lineIndex, MedicineSkuValidationResult validated,
            SupplierActorContext actor, DateTimeOffset utcNow, CancellationToken ct = default)
        {
            if (MissingLookupError is not null)
            {
                return Task.FromResult(new CreateSkuLinkResult(false, Guid.Empty, string.Empty, MissingLookupError));
            }

            LastValidated = validated;
            LinkedLineIndex = lineIndex;
            AuditWritten = true;
            return Task.FromResult(new CreateSkuLinkResult(true, Guid.NewGuid(), "MED-OCR-TEST1234"));
        }

        public Task<(bool ProposalFound, MedicineSkuLookupItem? Medicine)> LinkExistingAndAuditAsync(
            Guid tenantId, Guid proposalId, int lineIndex, Guid existingMedicineId,
            SupplierActorContext actor, DateTimeOffset utcNow, CancellationToken ct = default)
        {
            LinkedLineIndex = lineIndex;
            AuditWritten = true;
            return Task.FromResult((true, Duplicate));
        }
    }
}
