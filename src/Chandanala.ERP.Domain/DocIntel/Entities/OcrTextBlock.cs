using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.DocIntel.Entities;

public sealed class OcrTextBlock : AuditableEntity
{
    private OcrTextBlock()
    {
    }

    public Guid OcrRunId { get; private set; }

    public string BlockId { get; private set; } = string.Empty;

    public int PageNumber { get; private set; }

    public string Text { get; private set; } = string.Empty;

    public decimal Confidence { get; private set; }

    public string? BoundingBoxJson { get; private set; }

    public string? BlockType { get; private set; }

    public static OcrTextBlock Create(
        Guid ocrRunId,
        string blockId,
        int pageNumber,
        string text,
        decimal confidence,
        string? boundingBoxJson = null,
        string? blockType = null)
    {
        if (ocrRunId == Guid.Empty)
            throw new ArgumentException("OcrRunId is required.", nameof(ocrRunId));

        if (string.IsNullOrWhiteSpace(blockId))
            throw new ArgumentException("BlockId is required.", nameof(blockId));

        if (pageNumber < 1)
            throw new ArgumentOutOfRangeException(nameof(pageNumber), "PageNumber must be at least 1.");

        if (confidence is < 0m or > 1m)
            throw new ArgumentOutOfRangeException(nameof(confidence), "Confidence must be between 0 and 1.");

        return new OcrTextBlock
        {
            OcrRunId = ocrRunId,
            BlockId = blockId.Trim(),
            PageNumber = pageNumber,
            Text = text ?? string.Empty,
            Confidence = confidence,
            BoundingBoxJson = boundingBoxJson,
            BlockType = string.IsNullOrWhiteSpace(blockType) ? null : blockType.Trim()
        };
    }
}
