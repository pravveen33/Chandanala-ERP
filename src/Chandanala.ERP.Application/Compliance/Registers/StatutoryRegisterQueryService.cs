using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Compliance.Registers;

public sealed class StatutoryRegisterQueryService : IStatutoryRegisterQueryService
{
    private readonly IComplianceDbContext _complianceDb;

    public StatutoryRegisterQueryService(IComplianceDbContext complianceDb)
    {
        _complianceDb = complianceDb ?? throw new ArgumentNullException(nameof(complianceDb));
    }

    public async Task<IReadOnlyList<ScheduleH1RegisterRow>> GetScheduleH1EntriesAsync(
        StatutoryRegisterFilter filter,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var (fromUtc, toUtcExclusive) = ResolveDateBounds(filter);

        var query = _complianceDb.ScheduleH1RegisterEntries.AsNoTracking();

        if (fromUtc is not null)
            query = query.Where(e => e.RecordedAtUtc >= fromUtc.Value);

        if (toUtcExclusive is not null)
            query = query.Where(e => e.RecordedAtUtc < toUtcExclusive.Value);

        var rows = await query
            .OrderByDescending(e => e.RecordedAtUtc)
            .Select(e => new ScheduleH1RegisterRow(
                e.Id,
                e.EntryNumber,
                e.RecordedAtUtc,
                e.SaleId,
                e.InvoiceNumber,
                e.PrescriptionId,
                e.PrescriptionNumber,
                e.PatientName,
                e.PatientAddress,
                e.PrescriberName,
                e.PrescriberRegistrationNumber,
                e.MedicineId,
                e.MedicineNameSnapshot,
                e.BatchId,
                e.BatchNumber,
                e.QuantityDispensed,
                e.DispensedByPharmacistId,
                e.DispensedByPharmacistName,
                e.RetentionUntilDate))
            .ToListAsync(ct);

        if (string.IsNullOrWhiteSpace(filter.SearchTerm))
            return rows;

        var term = filter.SearchTerm.Trim();
        return rows
            .Where(r => MatchesSearchTerm(
                term,
                r.EntryNumber,
                r.InvoiceNumber,
                r.PrescriptionNumber,
                r.PatientName,
                r.PrescriberName,
                r.MedicineNameSnapshot,
                r.BatchNumber))
            .ToList();
    }

    public async Task<IReadOnlyList<ScheduleXRecordRow>> GetScheduleXEntriesAsync(
        StatutoryRegisterFilter filter,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var (fromUtc, toUtcExclusive) = ResolveDateBounds(filter);

        var query = _complianceDb.ScheduleXRecordEntries.AsNoTracking();

        if (fromUtc is not null)
            query = query.Where(e => e.RecordedAtUtc >= fromUtc.Value);

        if (toUtcExclusive is not null)
            query = query.Where(e => e.RecordedAtUtc < toUtcExclusive.Value);

        var rows = await query
            .OrderByDescending(e => e.RecordedAtUtc)
            .Select(e => new ScheduleXRecordRow(
                e.Id,
                e.EntryNumber,
                e.RecordedAtUtc,
                e.SaleId,
                e.InvoiceNumber,
                e.PrescriptionId,
                e.PrescriptionNumber,
                e.PatientName,
                e.PatientAddress,
                e.PrescriberName,
                e.PrescriberRegistrationNumber,
                e.MedicineId,
                e.MedicineNameSnapshot,
                e.BatchId,
                e.BatchNumber,
                e.QuantityDispensed,
                e.DuplicateCopyReference,
                e.DuplicateCopySha256,
                e.DispensedByPharmacistId,
                e.DispensedByPharmacistName,
                e.RetentionUntilDate))
            .ToListAsync(ct);

        if (string.IsNullOrWhiteSpace(filter.SearchTerm))
            return rows;

        var term = filter.SearchTerm.Trim();
        return rows
            .Where(r => MatchesSearchTerm(
                term,
                r.EntryNumber,
                r.InvoiceNumber,
                r.PrescriptionNumber,
                r.PatientName,
                r.PrescriberName,
                r.MedicineNameSnapshot,
                r.BatchNumber))
            .ToList();
    }

    public string ExportScheduleH1Csv(IReadOnlyList<ScheduleH1RegisterRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var sb = new StringBuilder();
        sb.AppendLine("EntryNumber,RecordedAtUtc,InvoiceNumber,PrescriptionNumber,PatientName,PatientAddress,PrescriberName,PrescriberRegistrationNumber,MedicineName,BatchNumber,QuantityDispensed,DispensedByPharmacist,RetentionUntilDate");

        foreach (var row in rows)
        {
            sb.AppendLine(string.Join(",",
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
                EscapeCsvCell(row.QuantityDispensed.ToString(CultureInfo.InvariantCulture)),
                EscapeCsvCell(row.DispensedByPharmacistName),
                EscapeCsvCell(row.RetentionUntilDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))));
        }

        return sb.ToString();
    }

    public string ExportScheduleXCsv(IReadOnlyList<ScheduleXRecordRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var sb = new StringBuilder();
        sb.AppendLine("EntryNumber,RecordedAtUtc,InvoiceNumber,PrescriptionNumber,PatientName,PatientAddress,PrescriberName,PrescriberRegistrationNumber,MedicineName,BatchNumber,QuantityDispensed,DuplicateCopyReference,DuplicateCopySha256,DispensedByPharmacist,RetentionUntilDate");

        foreach (var row in rows)
        {
            sb.AppendLine(string.Join(",",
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
                EscapeCsvCell(row.QuantityDispensed.ToString(CultureInfo.InvariantCulture)),
                EscapeCsvCell(row.DuplicateCopyReference),
                EscapeCsvCell(row.DuplicateCopySha256),
                EscapeCsvCell(row.DispensedByPharmacistName),
                EscapeCsvCell(row.RetentionUntilDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))));
        }

        return sb.ToString();
    }

    private static (DateTimeOffset? FromUtc, DateTimeOffset? ToUtcExclusive) ResolveDateBounds(
        StatutoryRegisterFilter filter)
    {
        if (filter.FromDate is not null && filter.ToDate is not null && filter.FromDate > filter.ToDate)
            throw new ArgumentException("FromDate cannot be after ToDate.", nameof(filter));

        DateTimeOffset? fromUtc = filter.FromDate is { } fromDate
            ? new DateTimeOffset(fromDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
            : null;

        DateTimeOffset? toUtcExclusive = filter.ToDate is { } toDate
            ? new DateTimeOffset(toDate.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
            : null;

        return (fromUtc, toUtcExclusive);
    }

    private static bool MatchesSearchTerm(string term, params string?[] fields)
    {
        foreach (var field in fields)
        {
            if (!string.IsNullOrEmpty(field) && field.Contains(term, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static string EscapeCsvCell(string? value)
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
