using System.Data;
using Chandanala.ERP.Application.Operations.Sales;
using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Chandanala.ERP.Infrastructure.Persistence.Operations;

public sealed class WholesaleBatchReservationService : IWholesaleBatchReservationService
{
    public const string SetTenantConfigSql =
        "SELECT set_config('app.tenant_id', @tenant_id, true);";

    public const string AtomicReserveBatchSql = """
        UPDATE operations.batches
        SET "ReservedQuantity" = "ReservedQuantity" + @reserve_qty,
            "LastModifiedUtc" = timezone('utc', now())
        WHERE "Id" = @batch_id
          AND "IsActive" = TRUE
          AND "Status" = 'Active'
          AND ("QuantityAvailable" - "ReservedQuantity") >= @reserve_qty;
        """;

    private readonly OperationsDbContext _operationsDb;
    private readonly TimeProvider _timeProvider;

    public WholesaleBatchReservationService(
        OperationsDbContext operationsDb,
        TimeProvider? timeProvider = null)
    {
        _operationsDb = operationsDb ?? throw new ArgumentNullException(nameof(operationsDb));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public static string? ValidateRequest(ReserveBatchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.TenantId == Guid.Empty)
            return WholesaleBatchReservationBlockReasons.TenantRequired;

        if (request.BatchId == Guid.Empty ||
            request.Quantity <= 0 ||
            string.IsNullOrWhiteSpace(request.ReferenceType) ||
            string.IsNullOrWhiteSpace(request.ReferenceId))
        {
            return WholesaleBatchReservationBlockReasons.InvalidReservationRequest;
        }

        return null;
    }

    public static bool ShouldCommit(int affectedRows) => affectedRows == 1;

    public async Task<ReserveBatchResult> ReserveAtomicallyAsync(
        ReserveBatchRequest request,
        CancellationToken ct = default)
    {
        var validationError = ValidateRequest(request);
        if (validationError is not null)
        {
            return new ReserveBatchResult(
                Succeeded: false,
                ReservationId: null,
                BatchId: request.BatchId,
                RequestedQuantity: request.Quantity,
                AffectedRows: 0,
                BlockingReason: validationError);
        }

        await using var transaction = await _operationsDb.Database.BeginTransactionAsync(ct);
        var connection = _operationsDb.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;

        if (shouldClose)
        {
            await connection.OpenAsync(ct);
        }

        try
        {
            var dbTransaction = transaction.GetDbTransaction();

            await using (var tenantCommand = connection.CreateCommand())
            {
                tenantCommand.Transaction = dbTransaction;
                tenantCommand.CommandText = SetTenantConfigSql;

                var tenantParam = tenantCommand.CreateParameter();
                tenantParam.ParameterName = "@tenant_id";
                tenantParam.Value = request.TenantId.ToString("D");
                tenantCommand.Parameters.Add(tenantParam);

                await tenantCommand.ExecuteScalarAsync(ct);
            }

            int affectedRows;
            await using (var reserveCommand = connection.CreateCommand())
            {
                reserveCommand.Transaction = dbTransaction;
                reserveCommand.CommandText = AtomicReserveBatchSql;

                var batchParam = reserveCommand.CreateParameter();
                batchParam.ParameterName = "@batch_id";
                batchParam.Value = request.BatchId;
                reserveCommand.Parameters.Add(batchParam);

                var qtyParam = reserveCommand.CreateParameter();
                qtyParam.ParameterName = "@reserve_qty";
                qtyParam.Value = request.Quantity;
                reserveCommand.Parameters.Add(qtyParam);

                affectedRows = await reserveCommand.ExecuteNonQueryAsync(ct);
            }

            if (!ShouldCommit(affectedRows))
            {
                await transaction.RollbackAsync(ct);
                return new ReserveBatchResult(
                    Succeeded: false,
                    ReservationId: null,
                    BatchId: request.BatchId,
                    RequestedQuantity: request.Quantity,
                    AffectedRows: affectedRows,
                    BlockingReason: WholesaleBatchReservationBlockReasons.BatchReservationConflict);
            }

            var reservation = StockReservation.Create(
                batchId: request.BatchId,
                referenceType: request.ReferenceType,
                referenceId: request.ReferenceId,
                quantity: request.Quantity,
                expiresAtUtc: request.ExpiresAtUtc,
                createdAtUtc: _timeProvider.GetUtcNow().UtcDateTime,
                locationId: request.LocationId);

            _operationsDb.StockReservations.Add(reservation);
            await _operationsDb.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return new ReserveBatchResult(
                Succeeded: true,
                ReservationId: reservation.Id,
                BatchId: request.BatchId,
                RequestedQuantity: request.Quantity,
                AffectedRows: affectedRows,
                BlockingReason: null);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }
}
