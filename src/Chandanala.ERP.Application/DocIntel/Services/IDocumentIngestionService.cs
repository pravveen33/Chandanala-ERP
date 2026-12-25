using Chandanala.ERP.Domain.DocIntel.Enums;

namespace Chandanala.ERP.Application.DocIntel.Services;

public sealed record DocumentIngestionRequest(
    Stream Content,
    string OriginalFileName,
    string ContentType,
    DocumentType DocumentType,
    string UploadedBy,
    string? SourceChannel = null,
    string? BusinessDuplicateKey = null,
    string? Remarks = null);

public sealed record DocumentIngestionResult(
    bool IsDuplicate,
    Guid DocumentId,
    string DocumentCode,
    string Sha256Hash,
    string StoragePath,
    string? Message);

public interface IDocumentIngestionService
{
    Task<DocumentIngestionResult> IngestAsync(DocumentIngestionRequest request, CancellationToken ct = default);
}
