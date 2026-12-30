using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Medicines.Commands;
using Chandanala.ERP.Application.Medicines.Services;
using Chandanala.ERP.Domain.Medicines.Entities;
namespace Chandanala.ERP.Application.Medicines.CommandHandlers;

public sealed class CreateMedicineCommandHandler
{
    private readonly ICatalogDbContext _catalog;
    private readonly IProductCodeGenerator? _codeGenerator;
    public CreateMedicineCommandHandler(
        ICatalogDbContext catalog,
        IProductCodeGenerator? codeGenerator = null)
    {
        _catalog = catalog;
        _codeGenerator = codeGenerator;
    }
    public async Task<Guid> HandleAsync(
        string medicineCode,
        string brandName,
        string genericName,
        CancellationToken cancellationToken = default)
    {
        var resolvedCode = await ResolveMedicineCodeAsync(medicineCode, cancellationToken);
        var medicine = Medicine.Create(
            resolvedCode,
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
        var resolvedCode = await ResolveMedicineCodeAsync(command.MedicineCode, cancellationToken);
        var medicine = Medicine.Create(
            resolvedCode,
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
        await _catalog.Medicines.AddAsync(medicine, cancellationToken);
        await _catalog.SaveChangesAsync(cancellationToken);
        return medicine.Id;
    }
    private async Task<string> ResolveMedicineCodeAsync(
        string? medicineCode,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(medicineCode))
        {
            return medicineCode.Trim();
        }
        if (_codeGenerator is null)
        {
            throw new InvalidOperationException("Medicine code is required when no product code generator is configured.");
        }
        return await _codeGenerator.NextProductCodeAsync(cancellationToken: cancellationToken);
    }
}
