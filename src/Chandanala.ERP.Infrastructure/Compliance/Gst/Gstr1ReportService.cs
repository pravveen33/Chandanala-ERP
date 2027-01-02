using System.Data;
using System.Data.Common;
using Chandanala.ERP.Application.Compliance.Gst;
using Chandanala.ERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Infrastructure.Compliance.Gst;

/// <summary>
/// Strictly read-only query service over <c>analytics.v_gstr1_*</c> (<c>WITH (security_invoker = true)</c>).
/// Always opens its connection through EF Core (<see cref="OperationsDbContext"/>) so
/// <see cref="Persistence.Tenancy.TenantSessionDbConnectionInterceptor"/> binds <c>app.tenant_id</c>
/// and PostgreSQL <c>FORCE ROW LEVEL SECURITY</c> stays fail-closed.
/// </summary>
public sealed class Gstr1ReportService : IGstr1ReportService
{
    public const string Table4Sql = """
        SELECT
            invoice_number,
            invoice_date,
            customer_gstin,
            place_of_supply,
            is_inter_state,
            taxable_value,
            cgst_amount,
            sgst_amount,
            igst_amount,
            cess_amount,
            invoice_value_ex_roundoff
        FROM analytics.v_gstr1_table_4_b2b
        WHERE return_month = @return_month
        ORDER BY invoice_date ASC, invoice_number ASC;
        """;

    public const string Table7Sql = """
        SELECT
            channel,
            place_of_supply,
            gst_rate,
            taxable_value,
            cgst_amount,
            sgst_amount,
            igst_amount,
            cess_amount
        FROM analytics.v_gstr1_table_7_b2cs
        WHERE return_month = @return_month
        ORDER BY channel ASC, place_of_supply ASC, gst_rate ASC;
        """;

    public const string Table12Sql = """
        SELECT
            hsn_code,
            uqc,
            gst_rate,
            total_quantity,
            taxable_value,
            cgst_amount,
            sgst_amount,
            igst_amount,
            cess_amount,
            total_value
        FROM analytics.v_gstr1_table_12_hsn
        WHERE return_month = @return_month
        ORDER BY hsn_code ASC, uqc ASC, gst_rate ASC;
        """;

    public const string Table13Sql = """
        SELECT
            document_type,
            serial_from,
            serial_to,
            total_issued,
            cancelled_count,
            net_issued
        FROM analytics.v_gstr1_table_13_docs
        WHERE return_month = @return_month
        ORDER BY document_type ASC, serial_from ASC;
        """;

    private readonly IDbContextFactory<OperationsDbContext> _operationsDbFactory;

    public Gstr1ReportService(IDbContextFactory<OperationsDbContext> operationsDbFactory)
    {
        _operationsDbFactory = operationsDbFactory ?? throw new ArgumentNullException(nameof(operationsDbFactory));
    }

    public static DateOnly ResolveReturnMonth(Gstr1PeriodRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Year < 2000 || request.Year > 2100)
        {
            throw new ArgumentOutOfRangeException(nameof(request), request.Year, "Year must be between 2000 and 2100.");
        }

        if (request.Month < 1 || request.Month > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(request), request.Month, "Month must be between 1 and 12.");
        }

        return new DateOnly(request.Year, request.Month, 1);
    }

    public static decimal Round2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public async Task<Gstr1ReturnSnapshot> GetReturnSnapshotAsync(
        Gstr1PeriodRequest request,
        CancellationToken ct = default)
    {
        var returnMonth = ResolveReturnMonth(request);

        await using var operationsDb = await _operationsDbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var connection = operationsDb.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;

        if (openedHere)
        {
            // Open via EF Core DatabaseFacade so TenantSessionDbConnectionInterceptor always fires.
            await operationsDb.Database.OpenConnectionAsync(ct).ConfigureAwait(false);
        }

        try
        {
            var table4 = await QueryTable4Async(connection, returnMonth, ct).ConfigureAwait(false);
            var table7 = await QueryTable7Async(connection, returnMonth, ct).ConfigureAwait(false);
            var table12 = await QueryTable12Async(connection, returnMonth, ct).ConfigureAwait(false);
            var table13 = await QueryTable13Async(connection, returnMonth, ct).ConfigureAwait(false);

            return new Gstr1ReturnSnapshot(
                Year: request.Year,
                Month: request.Month,
                Table4B2B: table4,
                Table7B2CSmall: table7,
                Table12Hsn: table12,
                Table13DocumentsIssued: table13);
        }
        finally
        {
            if (openedHere)
            {
                await operationsDb.Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }
    }

    private static async Task<IReadOnlyList<Gstr1Table4B2BRow>> QueryTable4Async(
        DbConnection connection,
        DateOnly returnMonth,
        CancellationToken ct)
    {
        var rows = new List<Gstr1Table4B2BRow>();
        await using var cmd = CreatePeriodCommand(connection, Table4Sql, returnMonth);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            rows.Add(new Gstr1Table4B2BRow(
                InvoiceNumber: reader.GetString(0),
                InvoiceDate: DateOnly.FromDateTime(reader.GetDateTime(1)),
                CustomerGstin: reader.GetString(2),
                PlaceOfSupply: reader.GetString(3),
                IsInterState: reader.GetBoolean(4),
                TaxableValue: Round2(reader.GetDecimal(5)),
                CgstAmount: Round2(reader.GetDecimal(6)),
                SgstAmount: Round2(reader.GetDecimal(7)),
                IgstAmount: Round2(reader.GetDecimal(8)),
                CessAmount: Round2(reader.GetDecimal(9)),
                InvoiceValue: Round2(reader.GetDecimal(10))));
        }

        return rows;
    }

    private static async Task<IReadOnlyList<Gstr1Table7B2CSmallRow>> QueryTable7Async(
        DbConnection connection,
        DateOnly returnMonth,
        CancellationToken ct)
    {
        var rows = new List<Gstr1Table7B2CSmallRow>();
        await using var cmd = CreatePeriodCommand(connection, Table7Sql, returnMonth);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            rows.Add(new Gstr1Table7B2CSmallRow(
                Channel: reader.GetString(0),
                PlaceOfSupply: reader.GetString(1),
                GstRate: Round2(reader.GetDecimal(2)),
                TaxableValue: Round2(reader.GetDecimal(3)),
                CgstAmount: Round2(reader.GetDecimal(4)),
                SgstAmount: Round2(reader.GetDecimal(5)),
                IgstAmount: Round2(reader.GetDecimal(6)),
                CessAmount: Round2(reader.GetDecimal(7))));
        }

        return rows;
    }

    private static async Task<IReadOnlyList<Gstr1Table12HsnRow>> QueryTable12Async(
        DbConnection connection,
        DateOnly returnMonth,
        CancellationToken ct)
    {
        var rows = new List<Gstr1Table12HsnRow>();
        await using var cmd = CreatePeriodCommand(connection, Table12Sql, returnMonth);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            rows.Add(new Gstr1Table12HsnRow(
                HsnCode: reader.GetString(0),
                Uqc: reader.GetString(1),
                GstRate: Round2(reader.GetDecimal(2)),
                TotalQuantity: Round2(reader.GetDecimal(3)),
                TaxableValue: Round2(reader.GetDecimal(4)),
                CgstAmount: Round2(reader.GetDecimal(5)),
                SgstAmount: Round2(reader.GetDecimal(6)),
                IgstAmount: Round2(reader.GetDecimal(7)),
                CessAmount: Round2(reader.GetDecimal(8)),
                TotalValue: Round2(reader.GetDecimal(9))));
        }

        return rows;
    }

    private static async Task<IReadOnlyList<Gstr1Table13DocIssuedRow>> QueryTable13Async(
        DbConnection connection,
        DateOnly returnMonth,
        CancellationToken ct)
    {
        var rows = new List<Gstr1Table13DocIssuedRow>();
        await using var cmd = CreatePeriodCommand(connection, Table13Sql, returnMonth);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            rows.Add(new Gstr1Table13DocIssuedRow(
                DocumentType: reader.GetString(0),
                SerialFrom: reader.GetString(1),
                SerialTo: reader.GetString(2),
                TotalIssued: reader.GetInt32(3),
                CancelledCount: reader.GetInt32(4),
                NetIssued: reader.GetInt32(5)));
        }

        return rows;
    }

    private static DbCommand CreatePeriodCommand(DbConnection connection, string sql, DateOnly returnMonth)
    {
        var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.CommandType = CommandType.Text;

        var param = cmd.CreateParameter();
        param.ParameterName = "@return_month";
        param.DbType = DbType.Date;
        param.Value = returnMonth;
        cmd.Parameters.Add(param);

        return cmd;
    }
}
