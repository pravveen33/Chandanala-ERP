using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Manufacturers.Commands;
using Chandanala.ERP.Domain.Medicines.Entities;
namespace Chandanala.ERP.Application.Manufacturers.CommandHandlers;

public sealed class CreateManufacturerCommandHandler
{
    private readonly ICatalogDbContext _catalog;
    public CreateManufacturerCommandHandler(ICatalogDbContext catalog)
    {
        _catalog = catalog;
    }
    public async Task<Guid> HandleAsync(
        CreateManufacturerCommand command,
        CancellationToken cancellationToken = default)
    {
        var manufacturer = Manufacturer.Create(command.Code, command.Name);
        manufacturer.UpdateDetails(
            command.ShortName,
            command.LicenseNumber,
            command.GSTNumber,
            command.ContactPerson,
            command.Phone,
            command.Email,
            command.Address,
            command.City,
            command.State,
            command.Pincode);
        await _catalog.Manufacturers.AddAsync(manufacturer, cancellationToken);
        await _catalog.SaveChangesAsync(cancellationToken);
        return manufacturer.Id;
    }
}