using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Medicines.DTOs;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Application.Medicines.QueryHandlers;

public sealed class GetMedicineByIdQueryHandler
{
    private readonly ICatalogDbContext _catalog;
    public GetMedicineByIdQueryHandler(ICatalogDbContext catalog)
    {
        _catalog = catalog;
    }
    public async Task<MedicineDto?> HandleAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await _catalog.Medicines
            .AsNoTracking()
            .Where(m => m.Id == id)
            .Select(m => new MedicineDto
            {
                Id = m.Id,
                MedicineCode = m.MedicineCode,
                BrandName = m.BrandName,
                GenericName = m.GenericName,
                Barcode = m.Barcode,
                ManufacturerId = m.ManufacturerId,
                CategoryId = m.CategoryId,
                DosageFormId = m.DosageFormId,
                RouteOfAdministrationId = m.RouteOfAdministrationId,
                ReleaseTypeId = m.ReleaseTypeId,
                PackagingTypeId = m.PackagingTypeId,
                PackTypeId = m.PackTypeId,
                PackSizeId = m.PackSizeId,
                UnitOfMeasureId = m.UnitOfMeasureId,
                StorageConditionId = m.StorageConditionId,
                MedicineScheduleId = m.MedicineScheduleId,
                RackId = m.RackId,
                ShelfId = m.ShelfId,
                HsnCode = m.HsnCode,
                GstPercent = m.GstPercent,
                Remarks = m.Remarks,
                MinimumStock = m.MinimumStock,
                MaximumStock = m.MaximumStock,
                ReorderLevel = m.ReorderLevel,
                RequiresPrescription = m.RequiresPrescription,
                AllowRetailSale = m.AllowRetailSale,
                AllowDistributionSale = m.AllowDistributionSale,
                IsActive = m.IsActive,
                IsDiscontinued = m.IsDiscontinued
            })
            .FirstOrDefaultAsync(cancellationToken);
    }
}
