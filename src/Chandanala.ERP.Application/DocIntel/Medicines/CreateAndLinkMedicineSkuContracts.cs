namespace Chandanala.ERP.Application.DocIntel.Medicines;

public enum CreateAndLinkMedicineSkuStatus
{
    CreatedAndLinked,
    DuplicateSkuConflict,
    Forbidden,
    NotFound,
    ValidationFailed
}

public sealed record CreateAndLinkMedicineSkuCommand(
    Guid ProposalId,
    int LineIndex,
    string Name,
    string HsnCode,
    decimal GstPercent,
    int PackSize,
    decimal? Mrp,
    string DrugSchedule,
    bool ScheduleConfirmed,
    string? Manufacturer = null,
    string? GenericName = null,
    string? Barcode = null);

public sealed record CreateAndLinkMedicineSkuResult(
    CreateAndLinkMedicineSkuStatus Status,
    Guid? MedicineId,
    string? MedicineCode,
    string? ExistingMedicineName,
    string? DrugSchedule,
    IReadOnlyList<string> Errors,
    string? Message);

public sealed record MedicineSkuLookupItem(
    Guid Id,
    string MedicineCode,
    string BrandName,
    string? HsnCode,
    decimal GstPercent,
    string? Barcode);

public interface ICreateAndLinkMedicineSkuService
{
    Task<CreateAndLinkMedicineSkuResult> ExecuteAsync(
        CreateAndLinkMedicineSkuCommand command,
        CancellationToken ct = default);

    Task<CreateAndLinkMedicineSkuResult> LinkExistingAsync(
        Guid proposalId,
        int lineIndex,
        Guid existingMedicineId,
        CancellationToken ct = default);

    Task<IReadOnlyList<MedicineSkuLookupItem>> SearchExistingAsync(
        string? query,
        CancellationToken ct = default);
}
