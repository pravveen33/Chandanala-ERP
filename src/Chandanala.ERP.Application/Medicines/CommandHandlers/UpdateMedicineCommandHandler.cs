using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Medicines.Commands;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Application.Medicines.CommandHandlers;

public sealed class UpdateMedicineCommandHandler
{
    private readonly ICatalogDbContext _catalog;
    public UpdateMedicineCommandHandler(ICatalogDbContext catalog)
    {
        _catalog = catalog;
    }
    public async Task<bool> HandleAsync(
        Guid id,
        string brandName,
        CancellationToken cancellationToken = default)
    {
        var medicine = await _catalog.Medicines
            .FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (medicine is null)
            return false;
        medicine.Rename(brandName);
        await _catalog.SaveChangesAsync(cancellationToken);
        return true;
    }
    public async Task<bool> HandleAsync(
        UpdateMedicineCommand command,
        CancellationToken cancellationToken = default)
    {
        var medicine = await _catalog.Medicines
            .FirstOrDefaultAsync(m => m.Id == command.Id, cancellationToken);
        if (medicine is null)
            return false;
        medicine.Rename(command.BrandName);
        medicine.ChangeBarcode(command.Barcode);
        medicine.UpdateClassification(
            command.ManufacturerId,
            command.CategoryId,
            command.DosageFormId,
            command.PackTypeId,
            command.PackSizeId,
            command.UnitOfMeasureId,
            command.StorageConditionId,
            command.MedicineScheduleId,
            command.RackId,
            command.ShelfId,
            command.RouteOfAdministrationId,
            command.ReleaseTypeId,
            command.PackagingTypeId);
        medicine.UpdateDetails(
            command.GenericName,
            command.HsnCode,
            command.GstPercent,
            command.Remarks,
            command.RequiresPrescription);
        medicine.SetStockPolicy(
            command.MinimumStock,
            command.MaximumStock,
            command.ReorderLevel);
        medicine.UpdateProductAttributes(
            command.Strength,
            command.Composition,
            command.Division,
            command.WholesalePrice);
        medicine.SetProductStatus(command.Status);
        medicine.UpdateChannels(command.AllowRetailSale, command.AllowDistributionSale);
        await _catalog.SaveChangesAsync(cancellationToken);
        return true;
    }
}
