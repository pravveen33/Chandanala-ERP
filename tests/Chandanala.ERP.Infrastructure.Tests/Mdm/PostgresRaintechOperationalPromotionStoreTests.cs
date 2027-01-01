using Chandanala.ERP.Application;
using Chandanala.ERP.Application.Mdm;
using Chandanala.ERP.Domain.Mdm;
using Chandanala.ERP.Domain.Medicines.Entities;
using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Domain.Procurement.Entities;
using Chandanala.ERP.Infrastructure;
using Chandanala.ERP.Infrastructure.Persistence;
using Chandanala.ERP.Infrastructure.Persistence.Mdm;
using ChandanalaCore.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Chandanala.ERP.Infrastructure.Tests.Mdm;

public sealed class PostgresRaintechOperationalPromotionStoreTests
{
    private const string DummyConnectionString =
        "Host=localhost;Database=chandanala_test;Username=test;Password=test";

    private static readonly DateTimeOffset FixedUtc = new(2026, 12, 31, 5, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DependencyInjection_ResolvesPostgresPromotionStoreAsScoped()
    {
        var services = new ServiceCollection();
        services.AddDbContextFactory<CoreDbContext>(o => o.UseNpgsql(DummyConnectionString), ServiceLifetime.Scoped);
        services.AddDbContext<CatalogDbContext>(o => o.UseNpgsql(DummyConnectionString));
        services.AddDbContext<ProcurementDbContext>(o => o.UseNpgsql(DummyConnectionString));
        services.AddDbContext<OperationsDbContext>(o => o.UseNpgsql(DummyConnectionString));
        services.AddInfrastructure();
        services.AddApplication();

        var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(IRaintechOperationalPromotionStore));
        Assert.NotNull(descriptor);
        Assert.Equal(ServiceLifetime.Scoped, descriptor!.Lifetime);
        Assert.Equal(typeof(PostgresRaintechOperationalPromotionStore), descriptor.ImplementationType);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IRaintechOperationalPromotionStore>();
        Assert.IsType<PostgresRaintechOperationalPromotionStore>(store);
    }

    [Fact]
    public void ExistsChecks_DetectLocallyTrackedEntities_AndGuardAgainstDuplicates()
    {
        var (catalog, procurement, operations, core) = CreateContexts();
        using (catalog)
        using (procurement)
        using (operations)
        using (core)
        {
            var sup = Supplier.Create("RT-SUP-26", "Raintech Supplier 26");
            procurement.Suppliers.Add(sup);

            var med = Medicine.Create("RT-490", "Dolo 650", "Dolo 650");
            catalog.Medicines.Add(med);

            var purchase = Purchase.Create(
                purchaseNumber: "RT-2223-1304",
                supplierId: sup.Id,
                invoiceNumber: "PINV-1304-2022/25",
                invoiceDate: new DateOnly(2022, 7, 1),
                purchaseDate: new DateOnly(2022, 7, 1),
                subtotal: 100m,
                discountAmount: 0m,
                gstAmount: 12m,
                otherCharges: 0m,
                roundOff: 0m,
                grandTotal: 112m);
            procurement.Purchases.Add(purchase);

            var sle = StockLedgerEntry.Create(
                productId: med.Id,
                batchNumber: "4876500",
                expiryDate: new DateOnly(2027, 12, 31),
                tabletsPerStrip: 1,
                deltaTablets: 3,
                type: StockMovementType.PurchaseStrip,
                referenceDocNo: "RT-2223-1304",
                createdAtUtc: FixedUtc);
            operations.StockLedgerEntries.Add(sle);

            var store = new PostgresRaintechOperationalPromotionStore(
                catalog,
                procurement,
                operations,
                new InMemoryMdmIngestionStateStore());

            Assert.True(store.SupplierExists("RT-SUP-26"));
            Assert.True(store.SupplierExists(" rt-sup-26 "));
            Assert.True(store.MedicineExists("RT-490"));
            Assert.True(store.PurchaseExists("RT-2223-1304"));
            Assert.True(store.StockLedgerEntryExists(med.Id, "4876500", "RT-2223-1304", StockMovementType.PurchaseStrip));
        }
    }

    [Fact]
    public void RecordException_DelegatesToMdmStateStore_AndPreservesWarningMetadata()
    {
        var (catalog, procurement, operations, core) = CreateContexts();
        using (catalog)
        using (procurement)
        using (operations)
        using (core)
        {
            var excStore = new InMemoryMdmIngestionStateStore();
            var store = new PostgresRaintechOperationalPromotionStore(catalog, procurement, operations, excStore);

            store.RecordException(new ReconciliationExceptionEntry(
                BatchId: "PROMOTE-FY2022-23",
                SourceFiscalYear: "FY2022-23",
                SourceFile: "Purchase_Details.csv",
                EntityType: ExternalEntityType.PurchaseLine,
                NormalizedKey: "KEY-1",
                ExceptionCode: RaintechOperationalPromoter.InvertedMfgDateExceptionCode,
                Reason: "Inverted MfgDate",
                Severity: ReconciliationExceptionSeverity.Warning,
                Status: ExternalReferenceStatus.PendingReview,
                RecordedAtUtc: FixedUtc));

            var recorded = Assert.Single(excStore.GetExceptions());
            Assert.Equal(RaintechOperationalPromoter.InvertedMfgDateExceptionCode, recorded.ExceptionCode);
            Assert.Equal(ExternalReferenceStatus.PendingReview, recorded.Status);
            Assert.Equal("FY2022-23", recorded.SourceFiscalYear);
        }
    }

    private static (CatalogDbContext, ProcurementDbContext, OperationsDbContext, CoreDbContext) CreateContexts() =>
        (
            new CatalogDbContext(BuildOptions<CatalogDbContext>()),
            new ProcurementDbContext(BuildOptions<ProcurementDbContext>()),
            new OperationsDbContext(BuildOptions<OperationsDbContext>()),
            new CoreDbContext(BuildOptions<CoreDbContext>()));

    private static DbContextOptions<T> BuildOptions<T>() where T : DbContext =>
        new DbContextOptionsBuilder<T>().UseNpgsql(DummyConnectionString).Options;
}
