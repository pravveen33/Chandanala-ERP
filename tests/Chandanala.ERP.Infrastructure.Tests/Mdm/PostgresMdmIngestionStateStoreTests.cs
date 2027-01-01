using Chandanala.ERP.Application;
using Chandanala.ERP.Application.Mdm;
using Chandanala.ERP.Domain.Mdm;
using Chandanala.ERP.Infrastructure;
using Chandanala.ERP.Infrastructure.Persistence;
using Chandanala.ERP.Infrastructure.Persistence.Mdm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Chandanala.ERP.Infrastructure.Tests.Mdm;

public sealed class PostgresMdmIngestionStateStoreTests
{
    private const string DummyConnectionString =
        "Host=localhost;Database=chandanala_test;Username=test;Password=test";

    private static readonly DateTimeOffset FixedUtc = new(2026, 12, 29, 4, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CoreDbContextModel_ConfiguresMdmSchemaUniqueAndSupportingIndexes()
    {
        var options = new DbContextOptionsBuilder<CoreDbContext>()
            .UseNpgsql(DummyConnectionString)
            .Options;

        using var context = new CoreDbContext(options);

        // ExternalEntityReference
        var extType = context.Model.FindEntityType(typeof(ExternalEntityReference));
        Assert.NotNull(extType);
        Assert.Equal("mdm", extType!.GetSchema());
        Assert.Equal("external_entity_references", extType.GetTableName());

        var extRowVersion = extType.FindProperty(nameof(ExternalEntityReference.RowVersion));
        Assert.NotNull(extRowVersion);
        Assert.Equal("xmin", extRowVersion!.GetColumnName());
        Assert.True(extRowVersion.IsConcurrencyToken);

        var extUnique = extType.GetIndexes().SingleOrDefault(i => i.IsUnique);
        Assert.NotNull(extUnique);
        Assert.Equal(
            [
                nameof(ExternalEntityReference.SourceSystem),
                nameof(ExternalEntityReference.EntityType),
                nameof(ExternalEntityReference.ExternalId)
            ],
            extUnique!.Properties.Select(p => p.Name).ToArray());

        // MdmReconciliationException
        var excType = context.Model.FindEntityType(typeof(MdmReconciliationException));
        Assert.NotNull(excType);
        Assert.Equal("mdm", excType!.GetSchema());
        Assert.Equal("reconciliation_exceptions", excType.GetTableName());

        var excRowVersion = excType.FindProperty(nameof(MdmReconciliationException.RowVersion));
        Assert.NotNull(excRowVersion);
        Assert.Equal("xmin", excRowVersion!.GetColumnName());
        Assert.True(excRowVersion.IsConcurrencyToken);

        var excUnique = excType.GetIndexes().SingleOrDefault(i => i.IsUnique);
        Assert.NotNull(excUnique);
        Assert.Equal("UX_reconciliation_exceptions_natural_key", excUnique!.GetDatabaseName());
        Assert.Equal(
            [
                nameof(MdmReconciliationException.BatchId),
                nameof(MdmReconciliationException.SourceFiscalYear),
                nameof(MdmReconciliationException.SourceFile),
                nameof(MdmReconciliationException.EntityType),
                nameof(MdmReconciliationException.NormalizedKey),
                nameof(MdmReconciliationException.ExceptionCode)
            ],
            excUnique.Properties.Select(p => p.Name).ToArray());

        var readIndexes = excType.GetIndexes().Where(i => !i.IsUnique).ToList();
        Assert.Contains(readIndexes, i =>
            i.GetDatabaseName() == "IX_reconciliation_exceptions_fy_code_severity" &&
            i.Properties.Select(p => p.Name).SequenceEqual(
                [nameof(MdmReconciliationException.SourceFiscalYear), nameof(MdmReconciliationException.ExceptionCode), nameof(MdmReconciliationException.Severity)]));
        Assert.Contains(readIndexes, i =>
            i.GetDatabaseName() == "IX_reconciliation_exceptions_batch_recorded" &&
            i.Properties.Select(p => p.Name).SequenceEqual(
                [nameof(MdmReconciliationException.BatchId), nameof(MdmReconciliationException.RecordedAtUtc)]));

        // Snapshot alignment
        var migrationsAssembly = context.GetService<IMigrationsAssembly>();
        Assert.NotNull(migrationsAssembly.ModelSnapshot);
        var snapshotModel = migrationsAssembly.ModelSnapshot!.Model;
        Assert.NotNull(snapshotModel.FindEntityType(typeof(ExternalEntityReference).FullName!));
        Assert.NotNull(snapshotModel.FindEntityType(typeof(MdmReconciliationException).FullName!));
    }

    [Fact]
    public void TryAdd_WhenPostgresUniqueViolationOccurs_ReturnsFalseAndDetachesWithoutThrowing()
    {
        var pgEx = new PostgresException(
            "duplicate key value violates unique constraint",
            "ERROR",
            "ERROR",
            PostgresErrorCodes.UniqueViolation,
            constraintName: "UX_reconciliation_exceptions_natural_key");

        var interceptor = new AlwaysThrowUniqueViolationInterceptor(pgEx);
        var options = new DbContextOptionsBuilder<CoreDbContext>()
            .UseNpgsql(DummyConnectionString)
            .AddInterceptors(interceptor)
            .Options;

        var store = new PostgresMdmIngestionStateStore(new FixedCoreDbContextFactory(options));

        var extRef = ExternalEntityReference.Create(
            sourceSystem: "RAINTECH",
            entityType: ExternalEntityType.Product,
            externalId: "PRD-100",
            canonicalEntityId: Guid.NewGuid(),
            sourceFiscalYear: "FY2024-25",
            sourceSha256: new string('A', 64),
            status: ExternalReferenceStatus.Verified,
            createdAtUtc: FixedUtc);

        var exc = new ReconciliationExceptionEntry(
            BatchId: "BATCH-01",
            SourceFiscalYear: "FY2024-25",
            SourceFile: "EXC-FY2425-001.csv",
            EntityType: ExternalEntityType.StockMovement,
            NormalizedKey: "RAINTECH|FY2024-25|EXC-FY2425-001.CSV|5823|PRD-100|INV-99",
            ExceptionCode: "EXC-FY2425-001",
            Reason: "Duplicate movement",
            Severity: ReconciliationExceptionSeverity.Warning,
            Status: ExternalReferenceStatus.Ambiguous,
            RecordedAtUtc: FixedUtc);

        Assert.False(store.TryAddExternalReference(extRef));
        Assert.False(store.TryAddException(exc));
    }

    [Fact]
    public void MdmReconciliationException_Create_PreservesAndNormalizesKnownExceptionMetadata()
    {
        var missingName = MdmReconciliationException.Create(
            batchId: " BATCH-2425 ",
            sourceFiscalYear: "fy2024-25",
            sourceFile: "Purchase_Details.csv",
            entityType: ExternalEntityType.PurchaseLine,
            normalizedKey: "raintech|fy2024-25|purchase_details.csv|missing_product_name",
            exceptionCode: "exc-missing-product-name",
            reason: "2 purchase detail row(s) are missing ProductName.",
            severity: "Warning",
            status: ExternalReferenceStatus.PendingReview,
            recordedAtUtc: FixedUtc);

        Assert.Equal("BATCH-2425", missingName.BatchId);
        Assert.Equal("FY2024-25", missingName.SourceFiscalYear);
        Assert.Equal("Purchase_Details.csv", missingName.SourceFile);
        Assert.Equal(ExternalEntityType.PurchaseLine, missingName.EntityType);
        Assert.Equal("RAINTECH|FY2024-25|PURCHASE_DETAILS.CSV|MISSING_PRODUCT_NAME", missingName.NormalizedKey);
        Assert.Equal("EXC-MISSING-PRODUCT-NAME", missingName.ExceptionCode);
        Assert.Equal("Warning", missingName.Severity);
        Assert.Equal(ExternalReferenceStatus.PendingReview, missingName.Status);
        Assert.Equal(FixedUtc, missingName.RecordedAtUtc);
    }

    [Fact]
    public void DependencyInjection_InfrastructureCalledBeforeApplication_ResolvesPostgresStateStore()
    {
        var services = new ServiceCollection();
        services.AddDbContextFactory<CoreDbContext>(
            options => options.UseNpgsql(DummyConnectionString),
            ServiceLifetime.Scoped);
        services.AddInfrastructure();
        services.AddApplication();

        var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(IMdmIngestionStateStore));
        Assert.NotNull(descriptor);
        Assert.Equal(ServiceLifetime.Scoped, descriptor!.Lifetime);
        Assert.Equal(typeof(PostgresMdmIngestionStateStore), descriptor.ImplementationType);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IMdmIngestionStateStore>();
        Assert.IsType<PostgresMdmIngestionStateStore>(store);
    }

    private sealed class FixedCoreDbContextFactory(DbContextOptions<CoreDbContext> options)
        : IDbContextFactory<CoreDbContext>
    {
        public CoreDbContext CreateDbContext() => new(options);
    }

    private sealed class AlwaysThrowUniqueViolationInterceptor : SaveChangesInterceptor
    {
        private readonly PostgresException _pgException;

        public AlwaysThrowUniqueViolationInterceptor(PostgresException pgException)
        {
            _pgException = pgException;
        }

        public override InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result)
        {
            throw new DbUpdateException("Unique constraint violation", _pgException);
        }
    }
}
