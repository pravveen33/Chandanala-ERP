using Chandanala.ERP.Application;
using Chandanala.ERP.Application.Compliance.Registers;
using Chandanala.ERP.Application.Finance.Services;
using Chandanala.ERP.Application.Inventory.Services;
using Chandanala.ERP.Application.Operations.Sales;
using Chandanala.ERP.Domain.Administration.Entities;
using Chandanala.ERP.Domain.Compliance.Enums;
using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Infrastructure;
using Chandanala.ERP.Infrastructure.Persistence;
using Chandanala.ERP.Infrastructure.Persistence.Operations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chandanala.ERP.Infrastructure.Tests.Operations;

public sealed class SaleWorkflowServiceTests
{
    private const string DummyConnectionString =
        "Host=localhost;Database=chandanala_test;Username=test;Password=test";

    private static readonly DateTimeOffset FixedUtc = new(2027, 1, 2, 4, 30, 0, TimeSpan.Zero);

    [Fact]
    public void DependencyInjection_ResolvesSaleWorkflowServiceAsScoped()
    {
        var services = new ServiceCollection();
        services.AddSingleton(TimeProvider.System);
        services.AddDbContextFactory<CoreDbContext>(o => o.UseNpgsql(DummyConnectionString), ServiceLifetime.Scoped);
        services.AddDbContextFactory<OperationsDbContext>(o => o.UseNpgsql(DummyConnectionString), ServiceLifetime.Scoped);
        services.AddDbContext<FinanceDbContext>(o => o.UseNpgsql(DummyConnectionString));
        services.AddDbContext<ComplianceDbContext>(o => o.UseNpgsql(DummyConnectionString));
        services.AddScoped<Chandanala.ERP.Application.Abstractions.Persistence.IFinanceDbContext>(sp => sp.GetRequiredService<FinanceDbContext>());
        services.AddScoped<Chandanala.ERP.Application.Compliance.IComplianceDbContext>(sp => sp.GetRequiredService<ComplianceDbContext>());
        services.AddInfrastructure();
        services.AddApplication();

        var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(ISaleWorkflowService));
        Assert.NotNull(descriptor);
        Assert.Equal(ServiceLifetime.Scoped, descriptor!.Lifetime);
        Assert.Equal(typeof(SaleWorkflowService), descriptor.ImplementationType);
    }

    [Fact]
    public void SaleMathVerifier_RejectsTamperedTotals_AndComputesAuthoritativeValues()
    {
        var validLine = new CompleteSaleLineCommand(
            MedicineId: Guid.NewGuid(),
            MedicineName: "DOLO-650",
            BatchId: Guid.NewGuid(),
            BatchNo: "B1",
            Quantity: 2,
            BaseUnits: 2,
            UnitsPerStrip: 1,
            IsLooseUnit: false,
            Rate: 100m,
            Mrp: 120m,
            DiscountAmount: 0m,
            GstPercent: 12m,
            NetAmount: 224m,
            IsGstInclusive: false);

        var tampered = new CompleteSaleCommand(
            IdempotencyKey: "key-1",
            PaymentMode: "Cash",
            CustomerName: "Walk-in",
            CustomerMobile: null,
            DoctorName: null,
            PrescriptionReference: null,
            Subtotal: 200m,
            DiscountAmount: 0m,
            GstAmount: 24m,
            RoundOff: 0m,
            GrandTotal: 200m, // tampered (expected 224.00)
            Lines: [validLine],
            ActorUserId: Guid.NewGuid(),
            ActorUserName: "cashier",
            ActorRole: "Cashier");

        Assert.Throws<InvalidOperationException>(() => SaleMathVerifier.RecomputeAndValidate(tampered));

        var valid = tampered with { GrandTotal = 224m };
        var verified = SaleMathVerifier.RecomputeAndValidate(valid);
        Assert.Equal(200m, verified.Subtotal);
        Assert.Equal(24m, verified.GstAmount);
        Assert.Equal(224m, verified.GrandTotal);
        Assert.Single(verified.Lines);
        Assert.Equal(224m, verified.Lines[0].NetAmount);
    }

    [Fact]
    public void SaleMathVerifier_RejectsInvalidQuantityAndDiscount()
    {
        var zeroQty = BuildCommandWithLine(qty: 0, rate: 100m, discount: 0m, gst: 12m, net: 0m);
        Assert.Throws<InvalidOperationException>(() => SaleMathVerifier.RecomputeAndValidate(zeroQty));

        var overDiscount = BuildCommandWithLine(qty: 1, rate: 100m, discount: 150m, gst: 12m, net: 0m);
        Assert.Throws<InvalidOperationException>(() => SaleMathVerifier.RecomputeAndValidate(overDiscount));
    }

    [Fact]
    public async Task CompleteSale_RequiresIdempotencyKey_AndCancelSale_RequiresSaleId()
    {
        var opsOptions = new DbContextOptionsBuilder<OperationsDbContext>().UseNpgsql(DummyConnectionString).Options;
        var coreOptions = new DbContextOptionsBuilder<CoreDbContext>().UseNpgsql(DummyConnectionString).Options;
        var service = new SaleWorkflowService(
            new TestDbContextFactory<OperationsDbContext>(() => new OperationsDbContext(opsOptions)),
            new TestDbContextFactory<CoreDbContext>(() => new CoreDbContext(coreOptions)),
            new FakeSalePostingService(),
            new FakeStatutoryRegisterWriter(),
            TimeProvider.System);

        var missingKey = BuildCommandWithLine(qty: 1, rate: 100m, discount: 0m, gst: 12m, net: 112m) with { IdempotencyKey = "   " };
        await Assert.ThrowsAsync<ArgumentException>(() => service.CompleteSaleAsync(missingKey));

        await Assert.ThrowsAsync<ArgumentException>(() => service.CancelSaleAsync(new CancelSaleCommand(Guid.Empty, Guid.NewGuid(), "admin", "Admin")));
    }

    [Fact]
    public void CompleteAndCancelDomainContracts_DeductLedgerTriggerH1AndRestoreStock()
    {
        var medicineId = Guid.NewGuid();
        var batch = Batch.Create(
            medicineId: medicineId,
            batchNumber: "B100",
            expiryDate: new DateOnly(2028, 12, 31),
            purchaseRate: 80m,
            sellingPrice: 100m,
            mrp: 120m,
            gstPercentage: 12m,
            initialQuantity: 20,
            manufactureDate: new DateOnly(2026, 1, 1));

        var sale = Sale.Create("INV-001", new DateOnly(2027, 1, 2), 200m, 0m, 24m, 0m, 224m, "Cash", "Walk-in", idempotencyKey: "k1");
        batch.DeductStock(2);
        var ledger = StockLedgerWriter.CreateSaleEntry(batch, baseQuantitySold: 2, tabletsPerStrip: 1, isLooseUnit: false, invoiceNumber: sale.InvoiceNumber, utcNow: FixedUtc);
        var outTx = StockTransaction.Record(medicineId, batch.Id, StockTransactionType.SaleOut, -2, batch.QuantityAvailable, nameof(Sale), sale.Id, sale.InvoiceNumber, "sale");
        var createAudit = AuditLog.Create("Sales", nameof(Sale), sale.Id.ToString(), AuditActions.Create, "created");

        Assert.Equal(18, batch.QuantityAvailable);
        Assert.Equal(-2, ledger.DeltaTablets);
        Assert.Equal(-2, outTx.QuantityChange);
        Assert.Equal("Sales", createAudit.Module);
        Assert.True(StatutoryRegisterTrigger.RequiresEntry(RegulatoryScheduleType.ScheduleH1, ControlledSubstanceType.None));

        // Cancel restores stock + ReturnIn + status Cancelled (idempotent check)
        batch.AdjustStock(batch.QuantityAvailable + Math.Abs(outTx.QuantityChange));
        var returnTx = StockTransaction.Record(medicineId, batch.Id, StockTransactionType.ReturnIn, 2, batch.QuantityAvailable, nameof(Sale), sale.Id, sale.InvoiceNumber, "cancelled");
        sale.SetStatus(SaleStatus.Cancelled);

        Assert.Equal(20, batch.QuantityAvailable);
        Assert.Equal(2, returnTx.QuantityChange);
        Assert.Equal(SaleStatus.Cancelled, sale.Status);
    }

    private static CompleteSaleCommand BuildCommandWithLine(int qty, decimal rate, decimal discount, decimal gst, decimal net) =>
        new(
            IdempotencyKey: "idemp-1",
            PaymentMode: "Cash",
            CustomerName: "Walk-in",
            CustomerMobile: null,
            DoctorName: null,
            PrescriptionReference: null,
            Subtotal: Math.Round((qty * rate) - discount, 2),
            DiscountAmount: discount,
            GstAmount: Math.Round(((qty * rate) - discount) * gst / 100m, 2),
            RoundOff: 0m,
            GrandTotal: net,
            Lines:
            [
                new CompleteSaleLineCommand(
                    MedicineId: Guid.NewGuid(),
                    MedicineName: "Test Med",
                    BatchId: Guid.NewGuid(),
                    BatchNo: "B1",
                    Quantity: qty,
                    BaseUnits: qty,
                    UnitsPerStrip: 1,
                    IsLooseUnit: false,
                    Rate: rate,
                    Mrp: 120m,
                    DiscountAmount: discount,
                    GstPercent: gst,
                    NetAmount: net)
            ],
            ActorUserId: Guid.NewGuid(),
            ActorUserName: "cashier",
            ActorRole: "Cashier");

    private sealed class TestDbContextFactory<TContext>(Func<TContext> factory) : IDbContextFactory<TContext>
        where TContext : DbContext
    {
        public TContext CreateDbContext() => factory();
        public Task<TContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(factory());
    }

    private sealed class FakeSalePostingService : ISalePostingService
    {
        public Task<SalePostingResult> PostCompletedSaleAsync(PostCompletedSaleRequest request, CancellationToken ct = default)
            => Task.FromResult(new SalePostingResult(request.SaleId, Guid.NewGuid(), "JV-TEST-0001", request.GrandTotal));
    }

    private sealed class FakeStatutoryRegisterWriter : IStatutoryRegisterWriter
    {
        public Task<RecordDispenseComplianceResult> RecordDispenseAsync(RecordDispenseComplianceRequest request, CancellationToken ct = default)
            => Task.FromResult(new RecordDispenseComplianceResult(Guid.NewGuid(), null, Guid.NewGuid(), 1));
    }
}
