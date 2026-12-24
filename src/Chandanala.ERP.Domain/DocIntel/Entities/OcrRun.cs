using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.DocIntel.Entities;

public sealed class OcrRun : AuditableEntity
{
    private OcrRun()
    {
    }

    public Guid DocumentId { get; private set; }

    public string ProviderName { get; private set; } = string.Empty;

    public string? ProviderModel { get; private set; }

    public int RunNumber { get; private set; }

    public string Status { get; private set; } = "Started";

    public decimal AverageConfidence { get; private set; }

    public string? RawResponseJson { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public string? ErrorMessage { get; private set; }

    public static OcrRun Create(
        Guid documentId,
        string providerName,
        int runNumber,
        DateTimeOffset startedAt,
        string? providerModel = null)
    {
        if (documentId == Guid.Empty)
            throw new ArgumentException("DocumentId is required.", nameof(documentId));

        if (string.IsNullOrWhiteSpace(providerName))
            throw new ArgumentException("ProviderName is required.", nameof(providerName));

        if (runNumber < 1)
            throw new ArgumentOutOfRangeException(nameof(runNumber), "RunNumber must be at least 1.");

        return new OcrRun
        {
            DocumentId = documentId,
            ProviderName = providerName.Trim(),
            ProviderModel = string.IsNullOrWhiteSpace(providerModel) ? null : providerModel.Trim(),
            RunNumber = runNumber,
            Status = "Started",
            StartedAt = startedAt
        };
    }

    public void Complete(decimal averageConfidence, string? rawResponseJson, DateTimeOffset completedAt)
    {
        if (averageConfidence is < 0m or > 1m)
            throw new ArgumentOutOfRangeException(nameof(averageConfidence), "AverageConfidence must be between 0 and 1.");

        Status = "Completed";
        AverageConfidence = averageConfidence;
        RawResponseJson = rawResponseJson;
        CompletedAt = completedAt;
        ErrorMessage = null;
    }

    public void Fail(string errorMessage, DateTimeOffset completedAt)
    {
        if (string.IsNullOrWhiteSpace(errorMessage))
            throw new ArgumentException("ErrorMessage is required.", nameof(errorMessage));

        Status = "Failed";
        ErrorMessage = errorMessage.Trim();
        CompletedAt = completedAt;
    }
}
