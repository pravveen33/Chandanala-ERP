namespace Chandanala.ERP.Domain.Mdm;

/// <summary>
/// Durable persistence entity for structured MDM reconciliation exception records.
/// Preserves historical discrepancies without overwriting or dropping records.
/// </summary>
public sealed class MdmReconciliationException
{
    private MdmReconciliationException()
    {
    }

    public Guid Id { get; private set; }

    public string BatchId { get; private set; } = string.Empty;

    public string SourceFiscalYear { get; private set; } = string.Empty;

    public string SourceFile { get; private set; } = string.Empty;

    public ExternalEntityType EntityType { get; private set; }

    public string NormalizedKey { get; private set; } = string.Empty;

    public string ExceptionCode { get; private set; } = string.Empty;

    public string Reason { get; private set; } = string.Empty;

    public string Severity { get; private set; } = string.Empty;

    public ExternalReferenceStatus Status { get; private set; }

    public DateTimeOffset RecordedAtUtc { get; private set; }

    // Mapped to PostgreSQL system column xmin in EF configuration
    public uint RowVersion { get; private set; }

    public static MdmReconciliationException Create(
        string batchId,
        string sourceFiscalYear,
        string sourceFile,
        ExternalEntityType entityType,
        string normalizedKey,
        string exceptionCode,
        string reason,
        string severity,
        ExternalReferenceStatus status,
        DateTimeOffset recordedAtUtc,
        Guid? id = null)
    {
        if (string.IsNullOrWhiteSpace(batchId))
            throw new ArgumentException("BatchId is required.", nameof(batchId));

        if (string.IsNullOrWhiteSpace(sourceFiscalYear))
            throw new ArgumentException("SourceFiscalYear is required.", nameof(sourceFiscalYear));

        if (string.IsNullOrWhiteSpace(sourceFile))
            throw new ArgumentException("SourceFile is required.", nameof(sourceFile));

        if (!Enum.IsDefined(entityType))
            throw new ArgumentOutOfRangeException(nameof(entityType), entityType, "Unsupported external entity type.");

        if (string.IsNullOrWhiteSpace(normalizedKey))
            throw new ArgumentException("NormalizedKey is required.", nameof(normalizedKey));

        if (string.IsNullOrWhiteSpace(exceptionCode))
            throw new ArgumentException("ExceptionCode is required.", nameof(exceptionCode));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Reason is required.", nameof(reason));

        if (string.IsNullOrWhiteSpace(severity))
            throw new ArgumentException("Severity is required.", nameof(severity));

        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported external reference status.");

        if (id.HasValue && id.Value == Guid.Empty)
            throw new ArgumentException("Id cannot be empty when explicitly supplied.", nameof(id));

        return new MdmReconciliationException
        {
            Id = id ?? Guid.NewGuid(),
            BatchId = batchId.Trim(),
            SourceFiscalYear = sourceFiscalYear.Trim().ToUpperInvariant(),
            SourceFile = sourceFile.Trim(),
            EntityType = entityType,
            NormalizedKey = normalizedKey.Trim().ToUpperInvariant(),
            ExceptionCode = exceptionCode.Trim().ToUpperInvariant(),
            Reason = reason.Trim(),
            Severity = severity.Trim(),
            Status = status,
            RecordedAtUtc = recordedAtUtc.ToUniversalTime()
        };
    }
}
