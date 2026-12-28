using Chandanala.ERP.Domain.Medicines.Entities;

namespace Chandanala.ERP.Application.Medicines.Commands;

public sealed record CreateMedicineCommand(
    string MedicineCode,
    string BrandName,
    string GenericName,
    string Barcode = "",
    Guid ManufacturerId = default,
    Guid CategoryId = default,
    Guid DosageFormId = default,
    Guid PackTypeId = default,
    Guid? PackSizeId = null,
    Guid UnitOfMeasureId = default,
    Guid StorageConditionId = default,
    Guid MedicineScheduleId = default,
    Guid? RackId = null,
    Guid? ShelfId = null,
    string? HsnCode = null,
    decimal GstPercent = 0m,
    string? Remarks = null,
    int MinimumStock = 0,
    int MaximumStock = 0,
    int ReorderLevel = 0,
    bool RequiresPrescription = false,
    string? Strength = null,
    string? Composition = null,
    string? Division = null,
    decimal? WholesalePrice = null,
    ProductStatus Status = ProductStatus.Active,
    Guid? RouteOfAdministrationId = null,
    Guid? ReleaseTypeId = null,
    Guid? PackagingTypeId = null);
