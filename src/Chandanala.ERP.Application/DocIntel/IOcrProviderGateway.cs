using Chandanala.ERP.Domain.DocIntel.Enums;

namespace Chandanala.ERP.Application.DocIntel;

public sealed record OcrExtractionRequest(
    Guid DocumentId,
    DocumentType DocumentType,
    string StoragePath,
    string ContentType);

public sealed record OcrExtractedBlock(
    string BlockId,
    int PageNumber,
    string Text,
    decimal Confidence,
    string? BoundingBoxJson = null,
    string? BlockType = null);

public sealed record OcrExtractionResult(
    string ProviderName,
    string? ProviderModel,
    decimal AverageConfidence,
    string? RawResponseJson,
    IReadOnlyList<OcrExtractedBlock> Blocks);

public interface IOcrProviderGateway
{
    Task<OcrExtractionResult> ExtractAsync(OcrExtractionRequest request, CancellationToken ct = default);
}
