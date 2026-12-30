namespace Chandanala.ERP.Application.Medicines.Services;

/// <summary>
/// Editable draft suggestion returned by an <see cref="IMedicineAutoFillProvider"/>.
/// Callers must present suggestions for human review rather than auto-saving to Medicine Master.
/// </summary>
public sealed record MedicineAutoFillResult(
    string ProviderName,
    string? ExternalProductId,
    string ProductName,
    string? HsnCode,
    string? ManufacturerName,
    decimal? GstPercent,
    string? PackSize,
    string? SourceFiscalYear = null,
    string? SourceFile = null);

/// <summary>
/// Pluggable read-only provider supplying Medicine Master draft auto-fill suggestions
/// (e.g., from LocalCatalog or legacy Raintech drafts).
/// </summary>
public interface IMedicineAutoFillProvider
{
    string ProviderName { get; }

    Task<IReadOnlyList<MedicineAutoFillResult>> SearchAsync(
        string query,
        int maxResults = 10,
        CancellationToken cancellationToken = default);
}
