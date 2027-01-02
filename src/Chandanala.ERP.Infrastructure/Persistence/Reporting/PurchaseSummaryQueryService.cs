using System.Data;
using Chandanala.ERP.Application.Reporting.Purchases;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Infrastructure.Persistence.Reporting;

public sealed class PurchaseSummaryQueryService : IPurchaseSummaryQueryService
{
    private readonly IDbContextFactory<ProcurementDbContext> _procurementDbFactory;

    public PurchaseSummaryQueryService(IDbContextFactory<ProcurementDbContext> procurementDbFactory)
    {
        _procurementDbFactory = procurementDbFactory ?? throw new ArgumentNullException(nameof(procurementDbFactory));
    }

    public async Task<IReadOnlyList<PurchaseSummaryRow>> GetSummaryAsync(
        PurchaseSummaryFilter filter,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        await using var db = await _procurementDbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var connection = db.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
        {
            await db.Database.OpenConnectionAsync(ct).ConfigureAwait(false);
        }

        try
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT
                    tenant_id,
                    doc_date,
                    doc_month,
                    financial_year,
                    calendar_year,
                    supplier_id,
                    supplier_name,
                    supplier_gstin,
                    purchase_bill_count,
                    gross_taxable,
                    gross_cgst,
                    gross_sgst,
                    gross_igst,
                    gross_round_off,
                    gross_total,
                    return_note_count,
                    return_taxable,
                    return_cgst,
                    return_sgst,
                    return_igst,
                    return_total,
                    expiry_note_count,
                    expiry_taxable,
                    expiry_cgst,
                    expiry_sgst,
                    expiry_igst,
                    expiry_total
                FROM analytics.v_purchase_summary_supplier_daily
                WHERE (@from_date IS NULL OR doc_date >= @from_date)
                  AND (@to_date IS NULL OR doc_date <= @to_date)
                  AND (@supplier_id IS NULL OR supplier_id = @supplier_id)
                ORDER BY doc_date DESC, supplier_name ASC;
                """;

            AddParam(cmd, "@from_date", filter.FromDate.HasValue ? filter.FromDate.Value : DBNull.Value, DbType.Date);
            AddParam(cmd, "@to_date", filter.ToDate.HasValue ? filter.ToDate.Value : DBNull.Value, DbType.Date);
            AddParam(cmd, "@supplier_id", filter.SupplierId.HasValue ? filter.SupplierId.Value : DBNull.Value, DbType.Guid);

            var dailyRows = new List<PurchaseSummaryDailyRow>();
            await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                dailyRows.Add(new PurchaseSummaryDailyRow(
                    TenantId: reader.GetGuid(0),
                    DocDate: DateOnly.FromDateTime(reader.GetDateTime(1)),
                    DocMonth: DateOnly.FromDateTime(reader.GetDateTime(2)),
                    FinancialYear: reader.GetString(3),
                    CalendarYear: reader.GetInt32(4),
                    SupplierId: reader.GetGuid(5),
                    SupplierName: reader.GetString(6),
                    SupplierGstin: reader.IsDBNull(7) ? null : reader.GetString(7),
                    PurchaseBillCount: reader.GetInt32(8),
                    GrossTaxable: reader.GetDecimal(9),
                    GrossCgst: reader.GetDecimal(10),
                    GrossSgst: reader.GetDecimal(11),
                    GrossIgst: reader.GetDecimal(12),
                    GrossRoundOff: reader.GetDecimal(13),
                    GrossTotal: reader.GetDecimal(14),
                    ReturnNoteCount: reader.GetInt32(15),
                    ReturnTaxable: reader.GetDecimal(16),
                    ReturnCgst: reader.GetDecimal(17),
                    ReturnSgst: reader.GetDecimal(18),
                    ReturnIgst: reader.GetDecimal(19),
                    ReturnTotal: reader.GetDecimal(20),
                    ExpiryNoteCount: reader.GetInt32(21),
                    ExpiryTaxable: reader.GetDecimal(22),
                    ExpiryCgst: reader.GetDecimal(23),
                    ExpirySgst: reader.GetDecimal(24),
                    ExpiryIgst: reader.GetDecimal(25),
                    ExpiryTotal: reader.GetDecimal(26)));
            }

            return PurchaseSummaryAggregator.Aggregate(dailyRows, filter.GroupBy, filter.YearBasis);
        }
        finally
        {
            if (openedHere)
            {
                await db.Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }
    }

    public async Task<IReadOnlyList<PurchaseSupplierOption>> GetSuppliersAsync(CancellationToken ct = default)
    {
        await using var db = await _procurementDbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        return await db.Suppliers
            .AsNoTracking()
            .Where(s => !s.IsDeleted)
            .OrderBy(s => s.SupplierName)
            .Select(s => new PurchaseSupplierOption(s.Id, s.SupplierName, s.Gstin))
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    private static void AddParam(IDbCommand cmd, string name, object value, DbType dbType)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        p.DbType = dbType;
        cmd.Parameters.Add(p);
    }
}
