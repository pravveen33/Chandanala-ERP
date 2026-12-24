using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.DocIntel.Entities;

public sealed class EvidenceManifest : AuditableEntity
{
    private EvidenceManifest()
    {
    }

    public Guid DocumentId { get; private set; }

    public Guid ProposalId { get; private set; }

    public string Sha256Hash { get; private set; } = string.Empty;

    public string StoragePath { get; private set; } = string.Empty;

    public string TargetModule { get; private set; } = string.Empty;

    public Guid TargetEntityId { get; private set; }

    public string ManifestJson { get; private set; } = string.Empty;

    public DateTimeOffset SealedAt { get; private set; }

    public string SealedBy { get; private set; } = string.Empty;

    public static EvidenceManifest Create(
        Guid documentId,
        Guid proposalId,
        string sha256Hash,
        string storagePath,
        string targetModule,
        Guid targetEntityId,
        string manifestJson,
        DateTimeOffset sealedAt,
        string sealedBy)
    {
        if (documentId == Guid.Empty)
            throw new ArgumentException("DocumentId is required.", nameof(documentId));

        if (proposalId == Guid.Empty)
            throw new ArgumentException("ProposalId is required.", nameof(proposalId));

        if (string.IsNullOrWhiteSpace(sha256Hash))
            throw new ArgumentException("Sha256Hash is required.", nameof(sha256Hash));

        if (string.IsNullOrWhiteSpace(storagePath))
            throw new ArgumentException("StoragePath is required.", nameof(storagePath));

        if (string.IsNullOrWhiteSpace(targetModule))
            throw new ArgumentException("TargetModule is required.", nameof(targetModule));

        if (targetEntityId == Guid.Empty)
            throw new ArgumentException("TargetEntityId is required.", nameof(targetEntityId));

        if (string.IsNullOrWhiteSpace(manifestJson))
            throw new ArgumentException("ManifestJson is required.", nameof(manifestJson));

        if (string.IsNullOrWhiteSpace(sealedBy))
            throw new ArgumentException("SealedBy is required.", nameof(sealedBy));

        return new EvidenceManifest
        {
            DocumentId = documentId,
            ProposalId = proposalId,
            Sha256Hash = sha256Hash.Trim().ToLowerInvariant(),
            StoragePath = storagePath.Trim(),
            TargetModule = targetModule.Trim(),
            TargetEntityId = targetEntityId,
            ManifestJson = manifestJson,
            SealedAt = sealedAt,
            SealedBy = sealedBy.Trim()
        };
    }
}
