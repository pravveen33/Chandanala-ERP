namespace Chandanala.ERP.Domain.Mdm;

/// <summary>
/// Cross-reference mapping an external source-system identifier to a canonical CHANDANALA Guid.
/// </summary>
public sealed class ExternalEntityReference
{
    private ExternalEntityReference()
    {
    }

    public Guid Id { get; private set; }

    public string SourceSystem { get; private set; } = string.Empty;

    public ExternalEntityType EntityType { get; private set; }

    public string ExternalId { get; private set; } = string.Empty;

    public Guid CanonicalEntityId { get; private set; }

    public string SourceFiscalYear { get; private set; } = string.Empty;

    public string SourceSha256 { get; private set; } = string.Empty;

    public ExternalReferenceStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    // Mapped to PostgreSQL system column xmin in EF configuration
    public uint RowVersion { get; private set; }

    public static ExternalEntityReference Create(
        string sourceSystem,
        ExternalEntityType entityType,
        string externalId,
        Guid canonicalEntityId,
        string sourceFiscalYear,
        string sourceSha256,
        ExternalReferenceStatus status,
        DateTimeOffset createdAtUtc,
        Guid? id = null)
    {
        if (string.IsNullOrWhiteSpace(sourceSystem))
            throw new ArgumentException("SourceSystem is required.", nameof(sourceSystem));

        if (!Enum.IsDefined(entityType))
            throw new ArgumentOutOfRangeException(nameof(entityType), entityType, "Unsupported external entity type.");

        if (string.IsNullOrWhiteSpace(externalId))
            throw new ArgumentException("ExternalId is required.", nameof(externalId));

        if (canonicalEntityId == Guid.Empty)
            throw new ArgumentException("CanonicalEntityId cannot be empty.", nameof(canonicalEntityId));

        if (string.IsNullOrWhiteSpace(sourceFiscalYear))
            throw new ArgumentException("SourceFiscalYear is required.", nameof(sourceFiscalYear));

        var normalizedHash = sourceSha256?.Trim().ToUpperInvariant() ?? string.Empty;
        if (normalizedHash.Length != 64 || !IsHexString(normalizedHash))
            throw new ArgumentException("SourceSha256 must be a 64-character hexadecimal SHA-256 digest.", nameof(sourceSha256));

        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported external reference status.");

        if (id.HasValue && id.Value == Guid.Empty)
            throw new ArgumentException("Id cannot be empty when explicitly supplied.", nameof(id));

        return new ExternalEntityReference
        {
            Id = id ?? Guid.NewGuid(),
            SourceSystem = sourceSystem.Trim().ToUpperInvariant(),
            EntityType = entityType,
            ExternalId = externalId.Trim(),
            CanonicalEntityId = canonicalEntityId,
            SourceFiscalYear = sourceFiscalYear.Trim().ToUpperInvariant(),
            SourceSha256 = normalizedHash,
            Status = status,
            CreatedAtUtc = createdAtUtc.ToUniversalTime()
        };
    }

    private static bool IsHexString(string value)
    {
        foreach (var ch in value)
        {
            var isHex = (ch >= '0' && ch <= '9') || (ch >= 'A' && ch <= 'F');
            if (!isHex)
                return false;
        }

        return true;
    }
}
