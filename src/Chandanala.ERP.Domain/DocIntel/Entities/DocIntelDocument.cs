using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.DocIntel.Enums;

namespace Chandanala.ERP.Domain.DocIntel.Entities;

public sealed class DocIntelDocument : AuditableEntity
{
    private DocIntelDocument()
    {
    }

    public string DocumentCode { get; private set; } = string.Empty;

    public DocumentType DocumentType { get; private set; }

    public DocumentStatus Status { get; private set; } = DocumentStatus.Uploaded;

    public string OriginalFileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long FileSizeBytes { get; private set; }

    public string StoragePath { get; private set; } = string.Empty;

    public string Sha256Hash { get; private set; } = string.Empty;

    public string? BusinessDuplicateKey { get; private set; }

    public string? SourceChannel { get; private set; }

    public string UploadedBy { get; private set; } = string.Empty;

    public DateTimeOffset UploadedAt { get; private set; }

    public string? Remarks { get; private set; }

    public static DocIntelDocument Create(
        string documentCode,
        DocumentType documentType,
        string originalFileName,
        string contentType,
        long fileSizeBytes,
        string storagePath,
        string sha256Hash,
        string uploadedBy,
        DateTimeOffset uploadedAt,
        string? businessDuplicateKey = null,
        string? sourceChannel = null,
        string? remarks = null)
    {
        if (string.IsNullOrWhiteSpace(documentCode))
            throw new ArgumentException("DocumentCode is required.", nameof(documentCode));

        if (string.IsNullOrWhiteSpace(originalFileName))
            throw new ArgumentException("OriginalFileName is required.", nameof(originalFileName));

        if (string.IsNullOrWhiteSpace(contentType))
            throw new ArgumentException("ContentType is required.", nameof(contentType));

        if (fileSizeBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(fileSizeBytes), "FileSizeBytes must be greater than zero.");

        if (string.IsNullOrWhiteSpace(storagePath))
            throw new ArgumentException("StoragePath is required.", nameof(storagePath));

        if (string.IsNullOrWhiteSpace(sha256Hash))
            throw new ArgumentException("Sha256Hash is required.", nameof(sha256Hash));

        if (string.IsNullOrWhiteSpace(uploadedBy))
            throw new ArgumentException("UploadedBy is required.", nameof(uploadedBy));

        return new DocIntelDocument
        {
            DocumentCode = documentCode.Trim(),
            DocumentType = documentType,
            Status = DocumentStatus.Uploaded,
            OriginalFileName = originalFileName.Trim(),
            ContentType = contentType.Trim(),
            FileSizeBytes = fileSizeBytes,
            StoragePath = storagePath.Trim(),
            Sha256Hash = sha256Hash.Trim().ToLowerInvariant(),
            UploadedBy = uploadedBy.Trim(),
            UploadedAt = uploadedAt,
            BusinessDuplicateKey = string.IsNullOrWhiteSpace(businessDuplicateKey) ? null : businessDuplicateKey.Trim(),
            SourceChannel = string.IsNullOrWhiteSpace(sourceChannel) ? null : sourceChannel.Trim(),
            Remarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim()
        };
    }

    public void MarkProcessing() => Status = DocumentStatus.Processing;

    public void MarkExtracted() => Status = DocumentStatus.Extracted;

    public void MarkNeedsReview() => Status = DocumentStatus.NeedsReview;

    public void MarkApproved() => Status = DocumentStatus.Approved;

    public void MarkRejected(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Rejection reason is required.", nameof(reason));

        Status = DocumentStatus.Rejected;
        Remarks = reason.Trim();
    }

    public void MarkFailed(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Failure reason is required.", nameof(reason));

        Status = DocumentStatus.Failed;
        Remarks = reason.Trim();
    }

    public void SetBusinessDuplicateKey(string? businessDuplicateKey)
    {
        BusinessDuplicateKey = string.IsNullOrWhiteSpace(businessDuplicateKey)
            ? null
            : businessDuplicateKey.Trim();
    }
}
