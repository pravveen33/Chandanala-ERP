using System.Security.Cryptography;
using System.Text;
using Chandanala.ERP.Application.Mdm;
using Chandanala.ERP.Domain.Mdm;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Chandanala.ERP.Infrastructure.Persistence.Mdm;

/// <summary>
/// Durable PostgreSQL/EF Core 10 implementation of <see cref="IMdmIngestionStateStore"/>.
/// Persists only to the <c>mdm</c> schema (<c>external_entity_references</c> and <c>reconciliation_exceptions</c>)
/// with deterministic natural-key idempotency and zero mutations to live billing, stock, or GL tables.
/// </summary>
public sealed class PostgresMdmIngestionStateStore : IMdmIngestionStateStore
{
    private readonly IDbContextFactory<CoreDbContext> _dbContextFactory;

    public PostgresMdmIngestionStateStore(IDbContextFactory<CoreDbContext> dbContextFactory)
    {
        ArgumentNullException.ThrowIfNull(dbContextFactory);
        _dbContextFactory = dbContextFactory;
    }

    public bool TryAddExternalReference(ExternalEntityReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);

        using var dbContext = _dbContextFactory.CreateDbContext();
        dbContext.ExternalEntityReferences.Add(reference);
        try
        {
            dbContext.SaveChanges();
            return true;
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            dbContext.Entry(reference).State = EntityState.Detached;
            return false;
        }
    }

    public bool TryAddException(ReconciliationExceptionEntry exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var normalizedBatchId = exception.BatchId.Trim();
        var normalizedFy = exception.SourceFiscalYear.Trim().ToUpperInvariant();
        var normalizedFile = exception.SourceFile.Trim();
        var normalizedKey = exception.NormalizedKey.Trim().ToUpperInvariant();
        var normalizedCode = exception.ExceptionCode.Trim().ToUpperInvariant();

        var entity = MdmReconciliationException.Create(
            batchId: normalizedBatchId,
            sourceFiscalYear: normalizedFy,
            sourceFile: normalizedFile,
            entityType: exception.EntityType,
            normalizedKey: normalizedKey,
            exceptionCode: normalizedCode,
            reason: exception.Reason,
            severity: exception.Severity.ToString(),
            status: exception.Status,
            recordedAtUtc: exception.RecordedAtUtc,
            id: CreateDeterministicExceptionId(
                normalizedBatchId,
                normalizedFy,
                normalizedFile,
                exception.EntityType,
                normalizedKey,
                normalizedCode));

        using var dbContext = _dbContextFactory.CreateDbContext();
        dbContext.MdmReconciliationExceptions.Add(entity);
        try
        {
            dbContext.SaveChanges();
            return true;
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            dbContext.Entry(entity).State = EntityState.Detached;
            return false;
        }
    }

    public IReadOnlyList<ExternalEntityReference> GetExternalReferences()
    {
        using var dbContext = _dbContextFactory.CreateDbContext();
        return dbContext.ExternalEntityReferences
            .AsNoTracking()
            .OrderBy(r => r.SourceFiscalYear)
            .ThenBy(r => r.EntityType)
            .ThenBy(r => r.ExternalId)
            .ToList();
    }

    public IReadOnlyList<ReconciliationExceptionEntry> GetExceptions()
    {
        using var dbContext = _dbContextFactory.CreateDbContext();
        return dbContext.MdmReconciliationExceptions
            .AsNoTracking()
            .OrderBy(e => e.SourceFiscalYear)
            .ThenBy(e => e.ExceptionCode)
            .ThenBy(e => e.NormalizedKey)
            .AsEnumerable()
            .Select(e => new ReconciliationExceptionEntry(
                BatchId: e.BatchId,
                SourceFiscalYear: e.SourceFiscalYear,
                SourceFile: e.SourceFile,
                EntityType: e.EntityType,
                NormalizedKey: e.NormalizedKey,
                ExceptionCode: e.ExceptionCode,
                Reason: e.Reason,
                Severity: Enum.TryParse<ReconciliationExceptionSeverity>(e.Severity, ignoreCase: true, out var severity)
                    ? severity
                    : ReconciliationExceptionSeverity.Warning,
                Status: e.Status,
                RecordedAtUtc: e.RecordedAtUtc))
            .ToList();
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException pg &&
        string.Equals(pg.SqlState, PostgresErrorCodes.UniqueViolation, StringComparison.Ordinal);

    private static Guid CreateDeterministicExceptionId(
        string batchId,
        string sourceFiscalYear,
        string sourceFile,
        ExternalEntityType entityType,
        string normalizedKey,
        string exceptionCode)
    {
        var composite = $"MDM-EXC|{batchId}|{sourceFiscalYear}|{sourceFile}|{(int)entityType}|{normalizedKey}|{exceptionCode}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(composite));
        return new Guid(hash.AsSpan(0, 16));
    }
}
