using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Chandanala.ERP.Application.Compliance.Gst;

/// <summary>
/// Deterministic, zero-AI, BOM-free UTF-8 exporter for GSTR-1 Tables 4, 7, 12, and 13.
/// Reuses the repo's <see cref="UTF8Encoding"/> no-BOM and <see cref="CultureInfo.InvariantCulture"/> conventions.
/// </summary>
public sealed class Gstr1Exporter : IGstr1Exporter
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public Gstr1ExportArtifact ExportTable4B2B(Gstr1ReturnSnapshot snapshot, Gstr1ExportFormat format)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ValidatePeriod(snapshot.Year, snapshot.Month);

        var rows = snapshot.Table4B2B
            .OrderBy(r => r.InvoiceDate)
            .ThenBy(r => r.InvoiceNumber, StringComparer.OrdinalIgnoreCase)
            .Select(r => r with
            {
                TaxableValue = Round2(r.TaxableValue),
                CgstAmount = Round2(r.CgstAmount),
                SgstAmount = Round2(r.SgstAmount),
                IgstAmount = Round2(r.IgstAmount),
                CessAmount = Round2(r.CessAmount),
                InvoiceValue = Round2(r.InvoiceValue)
            })
            .ToArray();

        return format == Gstr1ExportFormat.Json
            ? BuildJsonArtifact($"gstr1-table4-b2b-{PeriodTag(snapshot)}.json", rows)
            : BuildCsvArtifact($"gstr1-table4-b2b-{PeriodTag(snapshot)}.csv", BuildTable4Csv(rows));
    }

    public Gstr1ExportArtifact ExportTable7B2CSmall(Gstr1ReturnSnapshot snapshot, Gstr1ExportFormat format)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ValidatePeriod(snapshot.Year, snapshot.Month);

        var rows = snapshot.Table7B2CSmall
            .OrderBy(r => r.Channel, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.PlaceOfSupply, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.GstRate)
            .Select(r => r with
            {
                GstRate = Round2(r.GstRate),
                TaxableValue = Round2(r.TaxableValue),
                CgstAmount = Round2(r.CgstAmount),
                SgstAmount = Round2(r.SgstAmount),
                IgstAmount = Round2(r.IgstAmount),
                CessAmount = Round2(r.CessAmount)
            })
            .ToArray();

        return format == Gstr1ExportFormat.Json
            ? BuildJsonArtifact($"gstr1-table7-b2cs-{PeriodTag(snapshot)}.json", rows)
            : BuildCsvArtifact($"gstr1-table7-b2cs-{PeriodTag(snapshot)}.csv", BuildTable7Csv(rows));
    }

    public Gstr1ExportArtifact ExportTable12Hsn(Gstr1ReturnSnapshot snapshot, Gstr1ExportFormat format)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ValidatePeriod(snapshot.Year, snapshot.Month);

        var rows = snapshot.Table12Hsn
            .OrderBy(r => r.HsnCode, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Uqc, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.GstRate)
            .Select(r => r with
            {
                GstRate = Round2(r.GstRate),
                TotalQuantity = Round2(r.TotalQuantity),
                TaxableValue = Round2(r.TaxableValue),
                CgstAmount = Round2(r.CgstAmount),
                SgstAmount = Round2(r.SgstAmount),
                IgstAmount = Round2(r.IgstAmount),
                CessAmount = Round2(r.CessAmount),
                TotalValue = Round2(r.TotalValue)
            })
            .ToArray();

        return format == Gstr1ExportFormat.Json
            ? BuildJsonArtifact($"gstr1-table12-hsn-{PeriodTag(snapshot)}.json", rows)
            : BuildCsvArtifact($"gstr1-table12-hsn-{PeriodTag(snapshot)}.csv", BuildTable12Csv(rows));
    }

    public Gstr1ExportArtifact ExportTable13DocumentsIssued(Gstr1ReturnSnapshot snapshot, Gstr1ExportFormat format)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ValidatePeriod(snapshot.Year, snapshot.Month);

        var rows = snapshot.Table13DocumentsIssued
            .OrderBy(r => r.DocumentType, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.SerialFrom, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return format == Gstr1ExportFormat.Json
            ? BuildJsonArtifact($"gstr1-table13-docs-{PeriodTag(snapshot)}.json", rows)
            : BuildCsvArtifact($"gstr1-table13-docs-{PeriodTag(snapshot)}.csv", BuildTable13Csv(rows));
    }

    private static string BuildTable4Csv(IReadOnlyList<Gstr1Table4B2BRow> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("InvoiceNumber,InvoiceDate,CustomerGstin,PlaceOfSupply,IsInterState,TaxableValue,CgstAmount,SgstAmount,IgstAmount,CessAmount,InvoiceValue");
        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(",",
                EscapeCsvCell(r.InvoiceNumber),
                EscapeCsvCell(r.InvoiceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                EscapeCsvCell(r.CustomerGstin),
                EscapeCsvCell(r.PlaceOfSupply),
                EscapeCsvCell(r.IsInterState ? "true" : "false"),
                FormatMoney(r.TaxableValue),
                FormatMoney(r.CgstAmount),
                FormatMoney(r.SgstAmount),
                FormatMoney(r.IgstAmount),
                FormatMoney(r.CessAmount),
                FormatMoney(r.InvoiceValue)));
        }

        return sb.ToString();
    }

    private static string BuildTable7Csv(IReadOnlyList<Gstr1Table7B2CSmallRow> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Channel,PlaceOfSupply,GstRate,TaxableValue,CgstAmount,SgstAmount,IgstAmount,CessAmount");
        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(",",
                EscapeCsvCell(r.Channel),
                EscapeCsvCell(r.PlaceOfSupply),
                FormatMoney(r.GstRate),
                FormatMoney(r.TaxableValue),
                FormatMoney(r.CgstAmount),
                FormatMoney(r.SgstAmount),
                FormatMoney(r.IgstAmount),
                FormatMoney(r.CessAmount)));
        }

        return sb.ToString();
    }

    private static string BuildTable12Csv(IReadOnlyList<Gstr1Table12HsnRow> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("HsnCode,Uqc,GstRate,TotalQuantity,TaxableValue,CgstAmount,SgstAmount,IgstAmount,CessAmount,TotalValue");
        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(",",
                EscapeCsvCell(r.HsnCode),
                EscapeCsvCell(r.Uqc),
                FormatMoney(r.GstRate),
                FormatMoney(r.TotalQuantity),
                FormatMoney(r.TaxableValue),
                FormatMoney(r.CgstAmount),
                FormatMoney(r.SgstAmount),
                FormatMoney(r.IgstAmount),
                FormatMoney(r.CessAmount),
                FormatMoney(r.TotalValue)));
        }

        return sb.ToString();
    }

    private static string BuildTable13Csv(IReadOnlyList<Gstr1Table13DocIssuedRow> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("DocumentType,SerialFrom,SerialTo,TotalIssued,CancelledCount,NetIssued");
        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(",",
                EscapeCsvCell(r.DocumentType),
                EscapeCsvCell(r.SerialFrom),
                EscapeCsvCell(r.SerialTo),
                r.TotalIssued.ToString(CultureInfo.InvariantCulture),
                r.CancelledCount.ToString(CultureInfo.InvariantCulture),
                r.NetIssued.ToString(CultureInfo.InvariantCulture)));
        }

        return sb.ToString();
    }

    private static Gstr1ExportArtifact BuildCsvArtifact(string fileName, string csv) =>
        new(fileName, "text/csv; charset=utf-8", Utf8NoBom.GetBytes(csv));

    private static Gstr1ExportArtifact BuildJsonArtifact<T>(string fileName, T payload)
    {
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        return new Gstr1ExportArtifact(fileName, "application/json; charset=utf-8", Utf8NoBom.GetBytes(json));
    }

    private static string PeriodTag(Gstr1ReturnSnapshot snapshot) =>
        $"{snapshot.Year:D4}{snapshot.Month:D2}";

    private static void ValidatePeriod(int year, int month)
    {
        if (year < 2000 || year > 2100)
        {
            throw new ArgumentOutOfRangeException(nameof(year), "Year must be between 2000 and 2100.");
        }

        if (month < 1 || month > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(month), "Month must be between 1 and 12.");
        }
    }

    private static decimal Round2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string FormatMoney(decimal value) =>
        Round2(value).ToString("0.00", CultureInfo.InvariantCulture);

    private static string EscapeCsvCell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (value.Contains('"') || value.Contains(',') || value.Contains('\r') || value.Contains('\n'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }

        return value;
    }
}
