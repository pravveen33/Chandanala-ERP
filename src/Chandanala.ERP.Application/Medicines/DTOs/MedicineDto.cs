using Chandanala.ERP.Domain.Medicines.Entities;

namespace Chandanala.ERP.Application.Medicines.DTOs;

public sealed class MedicineDto
{
    public Guid Id { get; init; }
    public string MedicineCode { get; init; } = string.Empty;
    public string BrandName { get; init; } = string.Empty;
    public string GenericName { get; init; } = string.Empty;
    public string? Strength { get; init; }
    public string? Composition { get; init; }
    public string? Division { get; init; }
    public decimal? WholesalePrice { get; init; }
    public ProductStatus Status { get; init; } = ProductStatus.Active;
    public string Barcode { get; init; } = string.Empty;
    public Guid ManufacturerId { get; init; }
    public Guid CategoryId { get; init; }
    public Guid DosageFormId { get; init; }
    public Guid? RouteOfAdministrationId { get; init; }
    public Guid? ReleaseTypeId { get; init; }
    public Guid? PackagingTypeId { get; init; }
    public Guid PackTypeId { get; init; }
    public Guid? PackSizeId { get; init; }
    public Guid UnitOfMeasureId { get; init; }
    public Guid StorageConditionId { get; init; }
    public Guid MedicineScheduleId { get; init; }
    public Guid? RackId { get; init; }
    public Guid? ShelfId { get; init; }
    public string? HsnCode { get; init; }
    public decimal GstPercent { get; init; }
    public string? Remarks { get; init; }
    public int MinimumStock { get; init; }
    public int MaximumStock { get; init; }
    public int ReorderLevel { get; init; }
    public bool RequiresPrescription { get; init; }
    public bool AllowRetailSale { get; init; } = true;
    public bool AllowDistributionSale { get; init; } = true;
    public bool IsActive { get; init; }
    public bool IsDiscontinued { get; init; }
}
