using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Chandanala.ERP.Application.Compliance.Registers;

/// <summary>
/// Deterministic, zero-AI, BOM-free UTF-8 exporter for unified Schedule H1 / Schedule X statutory registers.
/// Reuses <see cref="CultureInfo.InvariantCulture"/> and <see cref="EscapeCsvCell"/> conventions.
/// </summary>
public sealed class ScheduleRegisterExporter : IScheduleRegisterExporter
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public IReadOnlyList<ScheduleRegisterEntryRow> FilterAndSort(
        IReadOnlyList<ScheduleRegisterEntryRow> rows,
        ScheduleRegisterFilterRequest filter)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(filter);

        if (filter.ToDate < filter.FromDate)
        {
            throw new ArgumentException("ToDate must be greater than or equal to FromDate.", nameof(filter));
        }

        var fromUtc = new DateTimeOffset(filter.FromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        var toUtcExclusive = new DateTimeOffset(filter.ToDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        var classFilter = NormalizeFilter(filter.ScheduleClass);
        var invoiceFilter = NormalizeFilter(filter.InvoiceNumber);
        var batchFilter = NormalizeFilter(filter.BatchNumber);
        var searchFilter = NormalizeFilter(filter.SearchTerm);

        return rows
            .Where(r => r.RecordedAtUtc >= fromUtc && r.RecordedAtUtc < toUtcExclusive)
            .Where(r => classFilter is null || string.Equals(r.ScheduleClass, classFilter, StringComparison.OrdinalIgnoreCase))
            .Where(r => invoiceFilter is null || string.Equals(r.InvoiceNumber, invoiceFilter, StringComparison.OrdinalIgnoreCase))
            .Where(r => batchFilter is null || string.Equals(r.BatchNumber, batchFilter, StringComparison.OrdinalIgnoreCase))
            .Where(r => searchFilter is null || MatchesSearch(r, searchFilter))
            .OrderBy(r => r.RecordedAtUtc)
            .ThenBy(r => r.EntryNumber, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public ScheduleRegisterExportArtifact Export(
        IReadOnlyList<ScheduleRegisterEntryRow> rows,
        ScheduleRegisterFilterRequest filter,
        ScheduleRegisterExportFormat format)
    {
        var ordered = FilterAndSort(rows, filter);
        var classTag = string.IsNullOrWhiteSpace(filter.ScheduleClass)
            ? "h1-x"
            : filter.ScheduleClass.Trim().ToLowerInvariant();
        var fileStem = $"schedule-{classTag}-register-{filter.FromDate:yyyyMMdd}-{filter.ToDate:yyyyMMdd}";

        if (format == ScheduleRegisterExportFormat.Json)
        {
            var json = JsonSerializer.Serialize(ordered, JsonOptions);
            return new ScheduleRegisterExportArtifact(
                $"{fileStem}.json",
                "application/json; charset=utf-8",
                Utf8NoBom.GetBytes(json));
        }

        var csv = BuildCsv(ordered);
        return new ScheduleRegisterExportArtifact(
            $"{fileStem}.csv",
            "text/csv; charset=utf-8",
            Utf8NoBom.GetBytes(csv));
    }

    private static string BuildCsv(IReadOnlyList<ScheduleRegisterEntryRow> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("ScheduleClass,EntryNumber,RecordedAtUtc,InvoiceNumber,PrescriptionNumber,PatientName,PatientAddress,PrescriberName,PrescriberRegistrationNumber,MedicineNameSnapshot,BatchNumber,ExpiryDate,QuantityDispensed,DispensedByPharmacistId,DispensedByPharmacistName,DuplicateCopyReference,DuplicateCopySha256,RetentionUntilDate");

        foreach (var row in rows)
        {
            sb.AppendLine(string.Join(",",
                EscapeCsvCell(row.ScheduleClass),
                EscapeCsvCell(row.EntryNumber),
                EscapeCsvCell(row.RecordedAtUtc.ToString("O", CultureInfo.InvariantCulture)),
                EscapeCsvCell(row.InvoiceNumber),
                EscapeCsvCell(row.PrescriptionNumber),
                EscapeCsvCell(row.PatientName),
                EscapeCsvCell(row.PatientAddress),
                EscapeCsvCell(row.PrescriberName),
                EscapeCsvCell(row.PrescriberRegistrationNumber),
                EscapeCsvCell(row.MedicineNameSnapshot),
                EscapeCsvCell(row.BatchNumber),
                EscapeCsvCell(row.ExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                EscapeCsvCell(row.QuantityDispensed.ToString("0.00", CultureInfo.InvariantCulture)),
                EscapeCsvCell(row.DispensedByPharmacistId.ToString("D")),
                EscapeCsvCell(row.DispensedByPharmacistName),
                EscapeCsvCell(row.DuplicateCopyReference),
                EscapeCsvCell(row.DuplicateCopySha256),
                EscapeCsvCell(row.RetentionUntilDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))));
        }

        return sb.ToString();
    }

    private static bool MatchesSearch(ScheduleRegisterEntryRow row, string term) =>
        ContainsIgnoreCase(row.EntryNumber, term)
        || ContainsIgnoreCase(row.InvoiceNumber, term)
        || ContainsIgnoreCase(row.PrescriptionNumber, term)
        || ContainsIgnoreCase(row.PatientName, term)
        || ContainsIgnoreCase(row.PrescriberName, term)
        || ContainsIgnoreCase(row.PrescriberRegistrationNumber, term)
        || ContainsIgnoreCase(row.MedicineNameSnapshot, term)
        || ContainsIgnoreCase(row.BatchNumber, term);

    private static bool ContainsIgnoreCase(string? source, string term) =>
        !string.IsNullOrEmpty(source) && source.Contains(term, StringComparison.OrdinalIgnoreCase);

    private static string? NormalizeFilter(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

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
