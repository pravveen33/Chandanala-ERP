using System.Globalization;
using System.Text;

namespace Chandanala.ERP.Application.Reporting.Purchases;

public enum PurchaseSummaryGroupBy
{
    DayWise,
    Monthly,
    YearWise
}

public enum PurchaseSummaryYearBasis
{
    FinancialYear,
    CalendarYear
}

public sealed record PurchaseSummaryFilter(
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? SupplierId = null,
    PurchaseSummaryGroupBy GroupBy = PurchaseSummaryGroupBy.DayWise,
    PurchaseSummaryYearBasis YearBasis = PurchaseSummaryYearBasis.FinancialYear);

public sealed record PurchaseSummaryDailyRow(
    Guid TenantId,
    DateOnly DocDate,
    DateOnly DocMonth,
    string FinancialYear,
    int CalendarYear,
    Guid SupplierId,
    string SupplierName,
    string? SupplierGstin,
    int PurchaseBillCount,
    decimal GrossTaxable,
    decimal GrossCgst,
    decimal GrossSgst,
    decimal GrossIgst,
    decimal GrossRoundOff,
    decimal GrossTotal,
    int ReturnNoteCount,
    decimal ReturnTaxable,
    decimal ReturnCgst,
    decimal ReturnSgst,
    decimal ReturnIgst,
    decimal ReturnTotal,
    int ExpiryNoteCount,
    decimal ExpiryTaxable,
    decimal ExpiryCgst,
    decimal ExpirySgst,
    decimal ExpiryIgst,
    decimal ExpiryTotal);

public sealed record PurchaseSummaryRow(
    string PeriodLabel,
    Guid SupplierId,
    string SupplierName,
    string? SupplierGstin,
    int PurchaseBillCount,
    decimal GrossTaxable,
    decimal GrossCgst,
    decimal GrossSgst,
    decimal GrossIgst,
    decimal GrossRoundOff,
    decimal GrossTotal,
    int ReturnNoteCount,
    decimal ReturnTotal,
    int ExpiryNoteCount,
    decimal ExpiryTotal,
    decimal NetTaxable,
    decimal NetCgst,
    decimal NetSgst,
    decimal NetIgst,
    decimal NetTotal);

public sealed record PurchaseSummaryTotals(
    int PurchaseBillCount,
    decimal GrossTotal,
    int ReturnNoteCount,
    decimal ReturnTotal,
    int ExpiryNoteCount,
    decimal ExpiryTotal,
    decimal NetTaxable,
    decimal NetCgst,
    decimal NetSgst,
    decimal NetIgst,
    decimal NetTotal);

public sealed record PurchaseSupplierOption(
    Guid SupplierId,
    string SupplierName,
    string? SupplierGstin);

public interface IPurchaseSummaryQueryService
{
    Task<IReadOnlyList<PurchaseSummaryRow>> GetSummaryAsync(
        PurchaseSummaryFilter filter,
        CancellationToken ct = default);

    Task<IReadOnlyList<PurchaseSupplierOption>> GetSuppliersAsync(
        CancellationToken ct = default);
}

/// <summary>
/// Pure deterministic aggregator &amp; UTF-8 no-BOM CSV exporter for supplier-wise purchase summaries
/// (Gross Purchases - Regular Returns - Expiry Debit Notes = Net Purchases).
/// Uses Math.Abs on return and expiry source values to prevent double-negation.
/// </summary>
public static class PurchaseSummaryAggregator
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static string GetIndianFinancialYear(DateOnly date)
    {
        var startYear = date.Month >= 4 ? date.Year : date.Year - 1;
        return $"{startYear}-{(startYear + 1) % 100:D2}";
    }

    public static IReadOnlyList<PurchaseSummaryRow> Aggregate(
        IReadOnlyList<PurchaseSummaryDailyRow> dailyRows,
        PurchaseSummaryGroupBy groupBy,
        PurchaseSummaryYearBasis yearBasis = PurchaseSummaryYearBasis.FinancialYear)
    {
        ArgumentNullException.ThrowIfNull(dailyRows);

        return dailyRows
            .GroupBy(r => new
            {
                Period = groupBy switch
                {
                    PurchaseSummaryGroupBy.DayWise => r.DocDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    PurchaseSummaryGroupBy.Monthly => r.DocMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                    PurchaseSummaryGroupBy.YearWise => yearBasis == PurchaseSummaryYearBasis.FinancialYear
                        ? GetIndianFinancialYear(r.DocDate)
                        : r.CalendarYear.ToString(CultureInfo.InvariantCulture),
                    _ => r.DocDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                },
                r.SupplierId,
                r.SupplierName,
                r.SupplierGstin
            })
            .Select(g =>
            {
                var grossTaxable = RoundMoney(g.Sum(x => x.GrossTaxable));
                var grossCgst = RoundMoney(g.Sum(x => x.GrossCgst));
                var grossSgst = RoundMoney(g.Sum(x => x.GrossSgst));
                var grossIgst = RoundMoney(g.Sum(x => x.GrossIgst));
                var grossRoundOff = RoundMoney(g.Sum(x => x.GrossRoundOff));
                var grossTotal = RoundMoney(g.Sum(x => x.GrossTotal));

                var retTaxable = RoundMoney(g.Sum(x => Math.Abs(x.ReturnTaxable)));
                var retCgst = RoundMoney(g.Sum(x => Math.Abs(x.ReturnCgst)));
                var retSgst = RoundMoney(g.Sum(x => Math.Abs(x.ReturnSgst)));
                var retIgst = RoundMoney(g.Sum(x => Math.Abs(x.ReturnIgst)));
                var retTotal = RoundMoney(g.Sum(x => Math.Abs(x.ReturnTotal)));

                var expTaxable = RoundMoney(g.Sum(x => Math.Abs(x.ExpiryTaxable)));
                var expCgst = RoundMoney(g.Sum(x => Math.Abs(x.ExpiryCgst)));
                var expSgst = RoundMoney(g.Sum(x => Math.Abs(x.ExpirySgst)));
                var expIgst = RoundMoney(g.Sum(x => Math.Abs(x.ExpiryIgst)));
                var expTotal = RoundMoney(g.Sum(x => Math.Abs(x.ExpiryTotal)));

                return new PurchaseSummaryRow(
                    PeriodLabel: g.Key.Period,
                    SupplierId: g.Key.SupplierId,
                    SupplierName: g.Key.SupplierName,
                    SupplierGstin: g.Key.SupplierGstin,
                    PurchaseBillCount: g.Sum(x => x.PurchaseBillCount),
                    GrossTaxable: grossTaxable,
                    GrossCgst: grossCgst,
                    GrossSgst: grossSgst,
                    GrossIgst: grossIgst,
                    GrossRoundOff: grossRoundOff,
                    GrossTotal: grossTotal,
                    ReturnNoteCount: g.Sum(x => x.ReturnNoteCount),
                    ReturnTotal: retTotal,
                    ExpiryNoteCount: g.Sum(x => x.ExpiryNoteCount),
                    ExpiryTotal: expTotal,
                    NetTaxable: RoundMoney(grossTaxable - retTaxable - expTaxable),
                    NetCgst: RoundMoney(grossCgst - retCgst - expCgst),
                    NetSgst: RoundMoney(grossSgst - retSgst - expSgst),
                    NetIgst: RoundMoney(grossIgst - retIgst - expIgst),
                    NetTotal: RoundMoney(grossTotal - retTotal - expTotal));
            })
            .OrderByDescending(r => r.PeriodLabel, StringComparer.Ordinal)
            .ThenBy(r => r.SupplierName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static PurchaseSummaryTotals ComputeTotals(IReadOnlyList<PurchaseSummaryRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return new PurchaseSummaryTotals(
            PurchaseBillCount: rows.Sum(r => r.PurchaseBillCount),
            GrossTotal: RoundMoney(rows.Sum(r => r.GrossTotal)),
            ReturnNoteCount: rows.Sum(r => r.ReturnNoteCount),
            ReturnTotal: RoundMoney(rows.Sum(r => r.ReturnTotal)),
            ExpiryNoteCount: rows.Sum(r => r.ExpiryNoteCount),
            ExpiryTotal: RoundMoney(rows.Sum(r => r.ExpiryTotal)),
            NetTaxable: RoundMoney(rows.Sum(r => r.NetTaxable)),
            NetCgst: RoundMoney(rows.Sum(r => r.NetCgst)),
            NetSgst: RoundMoney(rows.Sum(r => r.NetSgst)),
            NetIgst: RoundMoney(rows.Sum(r => r.NetIgst)),
            NetTotal: RoundMoney(rows.Sum(r => r.NetTotal)));
    }

    public static string ExportToCsv(IReadOnlyList<PurchaseSummaryRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var sb = new StringBuilder();
        sb.AppendLine("Period,SupplierName,SupplierGstin,PurchaseBillCount,GrossTaxable,GrossCgst,GrossSgst,GrossIgst,GrossRoundOff,GrossTotal,ReturnNoteCount,ReturnTotal,ExpiryNoteCount,ExpiryTotal,NetTaxable,NetCgst,NetSgst,NetIgst,NetTotal");

        foreach (var row in rows)
        {
            sb.AppendLine(string.Join(",",
                EscapeCsv(row.PeriodLabel),
                EscapeCsv(row.SupplierName),
                EscapeCsv(row.SupplierGstin),
                row.PurchaseBillCount.ToString(CultureInfo.InvariantCulture),
                row.GrossTaxable.ToString("F2", CultureInfo.InvariantCulture),
                row.GrossCgst.ToString("F2", CultureInfo.InvariantCulture),
                row.GrossSgst.ToString("F2", CultureInfo.InvariantCulture),
                row.GrossIgst.ToString("F2", CultureInfo.InvariantCulture),
                row.GrossRoundOff.ToString("F2", CultureInfo.InvariantCulture),
                row.GrossTotal.ToString("F2", CultureInfo.InvariantCulture),
                row.ReturnNoteCount.ToString(CultureInfo.InvariantCulture),
                row.ReturnTotal.ToString("F2", CultureInfo.InvariantCulture),
                row.ExpiryNoteCount.ToString(CultureInfo.InvariantCulture),
                row.ExpiryTotal.ToString("F2", CultureInfo.InvariantCulture),
                row.NetTaxable.ToString("F2", CultureInfo.InvariantCulture),
                row.NetCgst.ToString("F2", CultureInfo.InvariantCulture),
                row.NetSgst.ToString("F2", CultureInfo.InvariantCulture),
                row.NetIgst.ToString("F2", CultureInfo.InvariantCulture),
                row.NetTotal.ToString("F2", CultureInfo.InvariantCulture)));
        }

        return sb.ToString();
    }

    public static byte[] ExportToUtf8Bytes(IReadOnlyList<PurchaseSummaryRow> rows) =>
        Utf8NoBom.GetBytes(ExportToCsv(rows));

    private static decimal RoundMoney(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var neutralized = value[0] is '=' or '+' or '-' or '@' or '\t' or '\r'
            ? $"'{value}"
            : value;

        if (neutralized.IndexOfAny([',', '"', '\r', '\n']) >= 0)
            return $"\"{neutralized.Replace("\"", "\"\"")}\"";

        return neutralized;
    }
}
