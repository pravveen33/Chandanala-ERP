using System.Data;
using Chandanala.ERP.Application.Compliance.Registers;
using Chandanala.ERP.Application.Finance.Services;
using Chandanala.ERP.Application.Inventory.Services;
using Chandanala.ERP.Application.Operations.Sales;
using Chandanala.ERP.Domain.Administration.Entities;
using Chandanala.ERP.Domain.Customers.Entities;
using Chandanala.ERP.Domain.Customers.Enums;
using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Chandanala.ERP.Infrastructure.Persistence.Operations;

/// <summary>
/// Authoritative ΩA → ΩX command service for completing and cancelling retail/wholesale sales.
/// Shares a single PostgreSQL connection and transaction between <see cref="OperationsDbContext"/>
/// and <see cref="CoreDbContext"/> so sale persistence, stock deduction, stock ledger entries,
/// and <see cref="AuditLog"/> writes commit or roll back atomically.
/// <para>
/// Boundary note: <see cref="IStatutoryRegisterWriter"/> (<see cref="ComplianceDbContext"/>) and
/// <see cref="ISalePostingService"/> (<see cref="FinanceDbContext"/>) execute immediately after
/// the atomic Operations+Core commit and return explicit reconciliation warnings on failure so a
/// transient GL/compliance error never silently hides a physically dispensed sale.
/// </para>
/// </summary>
public sealed class SaleWorkflowService : ISaleWorkflowService
{
    private readonly IDbContextFactory<OperationsDbContext> _operationsDbFactory;
    private readonly IDbContextFactory<CoreDbContext> _coreDbFactory;
    private readonly ISalePostingService _salePostingService;
    private readonly IStatutoryRegisterWriter _statutoryRegisterWriter;
    private readonly TimeProvider _timeProvider;
    private readonly Func<OperationsDbContext, IInvoiceNumberGenerator> _invoiceGeneratorFactory;

    public SaleWorkflowService(
        IDbContextFactory<OperationsDbContext> operationsDbFactory,
        IDbContextFactory<CoreDbContext> coreDbFactory,
        ISalePostingService salePostingService,
        IStatutoryRegisterWriter statutoryRegisterWriter,
        TimeProvider timeProvider,
        Func<OperationsDbContext, IInvoiceNumberGenerator>? invoiceGeneratorFactory = null)
    {
        _operationsDbFactory = operationsDbFactory ?? throw new ArgumentNullException(nameof(operationsDbFactory));
        _coreDbFactory = coreDbFactory ?? throw new ArgumentNullException(nameof(coreDbFactory));
        _salePostingService = salePostingService ?? throw new ArgumentNullException(nameof(salePostingService));
        _statutoryRegisterWriter = statutoryRegisterWriter ?? throw new ArgumentNullException(nameof(statutoryRegisterWriter));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _invoiceGeneratorFactory = invoiceGeneratorFactory
            ?? (db => new InvoiceNumberGenerator(db, _timeProvider));
    }

    public async Task<IReadOnlyList<Guid>> GetRetailSellableLocationIdsAsync(CancellationToken ct = default)
    {
        await using var operationsDb = await _operationsDbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        return await operationsDb.InventoryLocations
            .AsNoTracking()
            .Where(l => l.IsActive && l.IsRetailSellable)
            .Select(l => l.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Customer>> GetActiveWholesaleCustomersAsync(CancellationToken ct = default)
    {
        await using var coreDb = await _coreDbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        return await coreDb.Customers
            .AsNoTracking()
            .Where(c => c.IsActive && c.CustomerType == CustomerType.Wholesale)
            .OrderBy(c => c.FullName)
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    public async Task<CompleteSaleResult> CompleteSaleAsync(CompleteSaleCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (string.IsNullOrWhiteSpace(command.IdempotencyKey))
        {
            throw new ArgumentException("IdempotencyKey is required.", nameof(command));
        }

        // Authoritative server-side decimal math verification (never trust UI-submitted totals)
        var verified = SaleMathVerifier.RecomputeAndValidate(command);

        IReadOnlyList<NormalizedSalePaymentLeg>? normalizedPayments = null;
        var effectivePaymentMode = command.PaymentMode;
        if (command.Payments is { Count: > 0 })
        {
            normalizedPayments = SplitPaymentValidator.ValidateAndNormalize(
                command.Payments,
                verified.GrandTotal,
                command.CustomerId);
            effectivePaymentMode = normalizedPayments.Count == 1
                ? normalizedPayments[0].TenderMode
                : "Split";
        }

        await using var operationsDb = await _operationsDbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        await using var coreDb = await _coreDbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);

        var existingSale = await operationsDb.Sales
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.IdempotencyKey == command.IdempotencyKey, ct)
            .ConfigureAwait(false);

        if (existingSale is not null)
        {
            return new CompleteSaleResult(
                IsDuplicate: true,
                SaleId: existingSale.Id,
                InvoiceNumber: existingSale.InvoiceNumber,
                JournalEntryId: null,
                ComplianceWarning: null,
                GlWarning: null);
        }

        var utcNow = _timeProvider.GetUtcNow();
        var saleDate = DateOnly.FromDateTime(utcNow.UtcDateTime);
        Sale? persistedSale = null;

        await ExecuteSharedTransactionAsync(operationsDb, coreDb, async token =>
        {
            var invoiceGenerator = _invoiceGeneratorFactory(operationsDb);
            var invoiceNumber = await invoiceGenerator
                .NextInvoiceNumberAsync("INV", saleDate, token)
                .ConfigureAwait(false);

            var sale = Sale.Create(
                invoiceNumber: invoiceNumber,
                saleDate: saleDate,
                subtotal: verified.Subtotal,
                discountAmount: verified.DiscountAmount,
                gstAmount: verified.GstAmount,
                roundOff: verified.RoundOff,
                grandTotal: verified.GrandTotal,
                paymentMode: effectivePaymentMode,
                customerName: command.CustomerName,
                customerPhone: string.IsNullOrWhiteSpace(command.CustomerMobile) ? null : command.CustomerMobile.Trim(),
                doctorName: string.IsNullOrWhiteSpace(command.DoctorName) ? null : command.DoctorName.Trim(),
                remarks: string.IsNullOrWhiteSpace(command.PrescriptionReference) ? null : command.PrescriptionReference.Trim(),
                idempotencyKey: command.IdempotencyKey);

            operationsDb.Sales.Add(sale);

            if (normalizedPayments is not null)
            {
                foreach (var leg in normalizedPayments)
                {
                    operationsDb.SalePayments.Add(SalePayment.Create(
                        saleId: sale.Id,
                        tenderMode: leg.TenderMode,
                        amount: leg.Amount,
                        tenderedAmount: leg.TenderedAmount,
                        referenceNo: leg.ReferenceNo,
                        createdUtc: utcNow));
                }
            }

            for (var i = 0; i < command.Lines.Count; i++)
            {
                var line = command.Lines[i];
                var vLine = verified.Lines[i];
                var baseQty = line.BaseUnits > 0 ? line.BaseUnits : line.Quantity;

                var batch = await operationsDb.Batches.FindAsync([line.BatchId], token).ConfigureAwait(false);
                var soldUnitLabel = line.IsLooseUnit
                    ? "Tablet"
                    : (line.UnitsPerStrip > 1 ? "Strip" : "Unit");
                var conversionFactor = line.IsLooseUnit && line.UnitsPerStrip > 1
                    ? Math.Round(1m / line.UnitsPerStrip, 4, MidpointRounding.AwayFromZero)
                    : 1m;
                decimal? costRateSnapshot = batch is null
                    ? null
                    : (line.IsLooseUnit && line.UnitsPerStrip > 1
                        ? Math.Round(batch.PurchaseRate / line.UnitsPerStrip, 4, MidpointRounding.AwayFromZero)
                        : batch.PurchaseRate);

                operationsDb.SaleItems.Add(SaleItem.Create(
                    saleId: sale.Id,
                    medicineId: line.MedicineId,
                    batchId: line.BatchId,
                    batchNumber: line.BatchNo,
                    quantity: line.Quantity,
                    unitPrice: line.Rate,
                    mrp: line.Mrp,
                    discountPercentage: vLine.DiscountPercentage,
                    gstPercentage: line.GstPercent,
                    lineTotal: vLine.NetAmount,
                    costRateSnapshot: costRateSnapshot,
                    soldUnitLabel: soldUnitLabel,
                    conversionFactor: conversionFactor));

                if (batch is not null)
                {
                    batch.DeductStock(baseQty);
                    operationsDb.StockLedgerEntries.Add(StockLedgerWriter.CreateSaleEntry(
                        batch: batch,
                        baseQuantitySold: baseQty,
                        tabletsPerStrip: line.UnitsPerStrip,
                        isLooseUnit: line.IsLooseUnit,
                        invoiceNumber: sale.InvoiceNumber,
                        utcNow: utcNow));
                }

                operationsDb.StockTransactions.Add(StockTransaction.Record(
                    medicineId: line.MedicineId,
                    batchId: line.BatchId,
                    transactionType: StockTransactionType.SaleOut,
                    quantityChange: -baseQty,
                    balanceAfter: batch?.QuantityAvailable ?? 0,
                    referenceType: nameof(Sale),
                    referenceId: sale.Id,
                    referenceNumber: sale.InvoiceNumber,
                    remarks: $"Invoice {sale.InvoiceNumber} ({line.Quantity} {soldUnitLabel})"));
            }

            await operationsDb.SaveChangesAsync(token).ConfigureAwait(false);

            coreDb.AuditLogs.Add(AuditLog.Create(
                module: "Sales",
                entityName: nameof(Sale),
                entityId: sale.Id.ToString(),
                action: AuditActions.Create,
                details: $"Invoice {sale.InvoiceNumber} - {command.CustomerName} - {verified.GrandTotal:N2}"));
            await coreDb.SaveChangesAsync(token).ConfigureAwait(false);

            persistedSale = sale;
        }, ct).ConfigureAwait(false);

        var completedSale = persistedSale!;

        // Statutory register recording (ComplianceDbContext)
        string? complianceWarning = null;
        var pharmacistId = command.VerifiedByPharmacistId ?? Guid.Empty;
        var pharmacistDisplayName = string.IsNullOrWhiteSpace(command.ActorUserName)
            ? command.ActorRole
            : command.ActorUserName;
        var complianceFailures = new List<string>();

        foreach (var line in command.Lines)
        {
            if (!StatutoryRegisterTrigger.RequiresEntry(line.ScheduleType, line.ControlledSubstanceType))
            {
                continue;
            }

            try
            {
                var baseQty = line.BaseUnits > 0 ? line.BaseUnits : line.Quantity;
                await _statutoryRegisterWriter.RecordDispenseAsync(new RecordDispenseComplianceRequest(
                    SaleId: completedSale.Id,
                    InvoiceNumber: completedSale.InvoiceNumber,
                    PrescriptionId: line.PrescriptionId ?? Guid.Empty,
                    PrescriptionNumber: line.PrescriptionNumber ?? string.Empty,
                    PatientName: line.PatientName ?? command.CustomerName,
                    PatientAddress: null,
                    PrescriberName: line.PrescriberName ?? command.DoctorName ?? string.Empty,
                    PrescriberRegistrationNumber: string.IsNullOrWhiteSpace(line.PrescriberRegistrationNumber)
                        ? null
                        : line.PrescriberRegistrationNumber.Trim(),
                    MedicineId: line.MedicineId,
                    MedicineNameSnapshot: line.MedicineName,
                    BatchId: line.BatchId,
                    BatchNumber: line.BatchNo,
                    QuantityDispensed: baseQty,
                    ScheduleType: line.ScheduleType,
                    ControlledSubstanceType: line.ControlledSubstanceType,
                    DuplicateCopyReference: string.IsNullOrWhiteSpace(line.DuplicateCopyReference)
                        ? null
                        : line.DuplicateCopyReference.Trim(),
                    DuplicateCopySha256: null,
                    DispensedByPharmacistId: pharmacistId,
                    DispensedByPharmacistName: pharmacistDisplayName,
                    DispensedAtUtc: utcNow), ct).ConfigureAwait(false);
            }
            catch (Exception regEx)
            {
                complianceFailures.Add($"{line.MedicineName}: {regEx.Message}");
            }
        }

        if (complianceFailures.Count > 0)
        {
            complianceWarning =
                $"Sale {completedSale.InvoiceNumber} was saved, but statutory register recording failed for: {string.Join("; ", complianceFailures)}. Reconcile immediately.";
        }

        // GL posting (FinanceDbContext)
        Guid? journalEntryId = null;
        string? glWarning = null;
        try
        {
            var posting = await _salePostingService.PostCompletedSaleAsync(new PostCompletedSaleRequest(
                SaleId: completedSale.Id,
                InvoiceNumber: completedSale.InvoiceNumber,
                SaleDate: completedSale.SaleDate,
                Subtotal: completedSale.Subtotal,
                GstAmount: completedSale.GstAmount,
                RoundOff: completedSale.RoundOff,
                GrandTotal: completedSale.GrandTotal,
                PaymentMode: completedSale.PaymentMode,
                PostedBy: pharmacistDisplayName,
                CustomerId: command.CustomerId,
                Payments: command.Payments), ct).ConfigureAwait(false);
            journalEntryId = posting.JournalEntryId;
        }
        catch (Exception glEx)
        {
            glWarning = $"Sale {completedSale.InvoiceNumber} was saved, but GL posting failed: {glEx.Message}";
        }

        return new CompleteSaleResult(
            IsDuplicate: false,
            SaleId: completedSale.Id,
            InvoiceNumber: completedSale.InvoiceNumber,
            JournalEntryId: journalEntryId,
            ComplianceWarning: complianceWarning,
            GlWarning: glWarning);
    }

    public async Task<CancelSaleResult> CancelSaleAsync(CancelSaleCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.SaleId == Guid.Empty)
        {
            throw new ArgumentException("SaleId is required.", nameof(command));
        }

        await using var operationsDb = await _operationsDbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        await using var coreDb = await _coreDbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);

        CancelSaleResult? result = null;

        await ExecuteSharedTransactionAsync(operationsDb, coreDb, async token =>
        {
            var entity = await operationsDb.Sales.FindAsync([command.SaleId], token).ConfigureAwait(false);
            if (entity is null)
            {
                result = new CancelSaleResult(Cancelled: false, AlreadyCancelled: false, InvoiceNumber: string.Empty);
                return;
            }

            if (entity.Status == SaleStatus.Cancelled)
            {
                result = new CancelSaleResult(Cancelled: false, AlreadyCancelled: true, InvoiceNumber: entity.InvoiceNumber);
                return;
            }

            var items = await operationsDb.SaleItems
                .Where(si => si.SaleId == entity.Id)
                .ToListAsync(token)
                .ConfigureAwait(false);

            var saleOutTransactions = await operationsDb.StockTransactions
                .AsNoTracking()
                .Where(t => t.ReferenceType == nameof(Sale)
                    && t.ReferenceId == entity.Id
                    && t.TransactionType == StockTransactionType.SaleOut)
                .ToListAsync(token)
                .ConfigureAwait(false);

            foreach (var item in items)
            {
                var matchingTx = saleOutTransactions.FirstOrDefault(t =>
                    t.BatchId == item.BatchId && t.MedicineId == item.MedicineId);
                var restoreQty = matchingTx is not null
                    ? Math.Abs(matchingTx.QuantityChange)
                    : item.Quantity;

                if (matchingTx is not null)
                {
                    saleOutTransactions.Remove(matchingTx);
                }

                var batch = await operationsDb.Batches.FindAsync([item.BatchId], token).ConfigureAwait(false);
                if (batch is not null)
                {
                    batch.AdjustStock(batch.QuantityAvailable + restoreQty);
                }

                operationsDb.StockTransactions.Add(StockTransaction.Record(
                    medicineId: item.MedicineId,
                    batchId: item.BatchId,
                    transactionType: StockTransactionType.ReturnIn,
                    quantityChange: restoreQty,
                    balanceAfter: batch?.QuantityAvailable ?? 0,
                    referenceType: nameof(Sale),
                    referenceId: entity.Id,
                    referenceNumber: entity.InvoiceNumber,
                    remarks: $"Cancellation of Invoice {entity.InvoiceNumber}"));
            }

            entity.SetStatus(SaleStatus.Cancelled);
            await operationsDb.SaveChangesAsync(token).ConfigureAwait(false);

            coreDb.AuditLogs.Add(AuditLog.Create(
                module: "Sales",
                entityName: nameof(Sale),
                entityId: entity.Id.ToString(),
                action: AuditActions.Update,
                details: $"Invoice {entity.InvoiceNumber} cancelled - stock restored"));
            await coreDb.SaveChangesAsync(token).ConfigureAwait(false);

            result = new CancelSaleResult(Cancelled: true, AlreadyCancelled: false, InvoiceNumber: entity.InvoiceNumber);
        }, ct).ConfigureAwait(false);

        return result!;
    }

    private static async Task ExecuteSharedTransactionAsync(
        OperationsDbContext operationsDb,
        CoreDbContext coreDb,
        Func<CancellationToken, Task> action,
        CancellationToken ct)
    {
        if (!operationsDb.Database.IsRelational() || !coreDb.Database.IsRelational())
        {
            await action(ct).ConfigureAwait(false);
            return;
        }

        var connection = operationsDb.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
        {
            await operationsDb.Database.OpenConnectionAsync(ct).ConfigureAwait(false);
        }

        await using var transaction = await operationsDb.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        try
        {
            coreDb.Database.SetDbConnection(connection);
            await coreDb.Database.UseTransactionAsync(transaction.GetDbTransaction(), ct).ConfigureAwait(false);

            await action(ct).ConfigureAwait(false);

            await transaction.CommitAsync(ct).ConfigureAwait(false);
        }
        catch
        {
            await transaction.RollbackAsync(ct).ConfigureAwait(false);
            throw;
        }
        finally
        {
            await coreDb.Database.UseTransactionAsync(null, ct).ConfigureAwait(false);
            if (openedHere)
            {
                await operationsDb.Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }
    }
}
