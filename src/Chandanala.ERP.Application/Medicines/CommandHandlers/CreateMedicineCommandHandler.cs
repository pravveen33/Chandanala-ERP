using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Medicines.Commands;
using Chandanala.ERP.Domain.Medicines.Entities;
namespace Chandanala.ERP.Application.Medicines.CommandHandlers;

public sealed class CreateMedicineCommandHandler
{
    private readonly ICatalogDbContext _catalog;
    public CreateMedicineCommandHandler(ICatalogDbContext catalog)
    {
        _catalog = catalog;
    }
    public async Task<Guid> HandleAsync(
        string medicineCode,
        string brandName,
        string genericName,
        CancellationToken cancellationToken = default)
    {
        var medicine = Medicine.Create(
            medicineCode,
            brandName,
            genericName);
        await _catalog.Medicines.AddAsync(medicine, cancellationToken);
        await _catalog.SaveChangesAsync(cancellationToken);
        return medicine.Id;
    }
    public async Task<Guid> HandleAsync(
        CreateMedicineCommand command,
        CancellationToken cancellationToken = default)
    {
        var medicine = Medicine.Create(
            command.MedicineCode,
            command.BrandName,
            command.GenericName);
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
            command.ShelfId);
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
        await _catalog.Medicines.AddAsync(medicine, cancellationToken);
        await _catalog.SaveChangesAsync(cancellationToken);
        return medicine.Id;
    }
}
