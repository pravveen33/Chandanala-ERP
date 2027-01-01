using System.Data;
using Chandanala.ERP.Application.Finance.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Chandanala.ERP.Infrastructure.Persistence.Finance;

public sealed class WholesaleReceivablesAgingQueryService : IWholesaleReceivablesAgingQueryService
{
    public const string SetTenantConfigSql =
        "SELECT set_config('app.tenant_id', @tenant_id, true);";

    public const string SelectAgingViewSql = """
        SELECT
            customer_id,
            customer_code,
            customer_name,
            credit_limit,
            payment_terms_days,
            open_invoice_count,
            total_receivable,
            bucket_current,
            bucket_0_30,
            bucket_31_60,
            bucket_61_90,
            bucket_90_plus,
            oldest_due_date,
            max_days_overdue
        FROM analytics.v_wholesale_receivables_aging
        ORDER BY max_days_overdue DESC, total_receivable DESC, customer_name ASC;
        """;

    private readonly OperationsDbContext _operationsDb;

    public WholesaleReceivablesAgingQueryService(OperationsDbContext operationsDb)
    {
        _operationsDb = operationsDb ?? throw new ArgumentNullException(nameof(operationsDb));
    }

    public async Task<IReadOnlyList<WholesaleReceivablesAgingRowDto>> GetAgingAsync(
        Guid tenantId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        // Fail closed when tenant context is missing/empty.
        if (tenantId == Guid.Empty)
        {
            return [];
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
                tenantParam.Value = tenantId.ToString("D");
                tenantCommand.Parameters.Add(tenantParam);

                await tenantCommand.ExecuteScalarAsync(ct);
            }

            var rawRows = new List<WholesaleReceivablesAgingRowDto>();
            await using (var selectCommand = connection.CreateCommand())
            {
                selectCommand.Transaction = dbTransaction;
                selectCommand.CommandText = SelectAgingViewSql;

                await using var reader = await selectCommand.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    var creditLimit = reader.GetDecimal(3);
                    var totalReceivable = reader.GetDecimal(6);
                    var isCreditBlocked = creditLimit > 0m && totalReceivable > creditLimit;

                    DateOnly? oldestDueDate = reader.IsDBNull(12)
                        ? null
                        : DateOnly.FromDateTime(reader.GetDateTime(12));

                    rawRows.Add(new WholesaleReceivablesAgingRowDto(
                        CustomerId: reader.GetGuid(0),
                        CustomerCode: reader.GetString(1),
                        CustomerName: reader.GetString(2),
                        CreditLimit: creditLimit,
                        PaymentTermsDays: reader.GetInt32(4),
                        OpenInvoiceCount: reader.GetInt32(5),
                        TotalReceivable: totalReceivable,
                        BucketCurrent: reader.GetDecimal(7),
                        Bucket0To30: reader.GetDecimal(8),
                        Bucket31To60: reader.GetDecimal(9),
                        Bucket61To90: reader.GetDecimal(10),
                        Bucket90Plus: reader.GetDecimal(11),
                        OldestDueDate: oldestDueDate,
                        MaxDaysOverdue: reader.GetInt32(13),
                        IsOnHold: false,
                        IsCreditBlocked: isCreditBlocked));
                }
            }

            await transaction.CommitAsync(ct);
            return WholesaleReceivablesAgingProjector.ApplyRoleRedaction(rawRows, isAdmin);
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
