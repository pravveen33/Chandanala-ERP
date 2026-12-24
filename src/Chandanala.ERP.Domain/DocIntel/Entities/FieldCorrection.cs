using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.DocIntel.Enums;

namespace Chandanala.ERP.Domain.DocIntel.Entities;

public sealed class FieldCorrection : AuditableEntity
{
    private FieldCorrection()
    {
    }

    public Guid ProposalId { get; private set; }

    public string FieldName { get; private set; } = string.Empty;

    public string? OriginalValue { get; private set; }

    public string? CorrectedValue { get; private set; }

    public FieldValidationStatus ValidationStatus { get; private set; }

    public string CorrectedBy { get; private set; } = string.Empty;

    public DateTimeOffset CorrectedAt { get; private set; }

    public string? Notes { get; private set; }

    public static FieldCorrection Create(
        Guid proposalId,
        string fieldName,
        string? originalValue,
        string? correctedValue,
        FieldValidationStatus validationStatus,
        string correctedBy,
        DateTimeOffset correctedAt,
        string? notes = null)
    {
        if (proposalId == Guid.Empty)
            throw new ArgumentException("ProposalId is required.", nameof(proposalId));

        if (string.IsNullOrWhiteSpace(fieldName))
            throw new ArgumentException("FieldName is required.", nameof(fieldName));

        if (string.IsNullOrWhiteSpace(correctedBy))
            throw new ArgumentException("CorrectedBy is required.", nameof(correctedBy));

        return new FieldCorrection
        {
            ProposalId = proposalId,
            FieldName = fieldName.Trim(),
            OriginalValue = originalValue,
            CorrectedValue = correctedValue,
            ValidationStatus = validationStatus,
            CorrectedBy = correctedBy.Trim(),
            CorrectedAt = correctedAt,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }
}
