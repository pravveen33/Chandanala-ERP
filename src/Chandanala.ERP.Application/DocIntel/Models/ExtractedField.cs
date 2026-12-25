using Chandanala.ERP.Domain.DocIntel.Enums;

namespace Chandanala.ERP.Application.DocIntel.Models;

public sealed record ExtractedField<T>(
    string FieldName,
    string? OriginalText,
    T? NormalizedValue,
    decimal Confidence,
    string? SourceBlockId,
    FieldValidationStatus ValidationStatus)
{
    public static ExtractedField<T> Missing(string fieldName) =>
        new(fieldName, null, default, 0m, null, FieldValidationStatus.Missing);

    public static ExtractedField<T> Unreadable(
        string fieldName,
        string? originalText,
        decimal confidence,
        string? sourceBlockId) =>
        new(fieldName, originalText, default, confidence, sourceBlockId, FieldValidationStatus.Unreadable);
}
