using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Manufacturers.Commands;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Application.Manufacturers.CommandHandlers;

public sealed class UpdateManufacturerCommandHandler
{
    private readonly ICatalogDbContext _catalog;
    public UpdateManufacturerCommandHandler(ICatalogDbContext catalog)
    {
        _catalog = catalog;
    }
    public async Task<bool> HandleAsync(
        UpdateManufacturerCommand command,
        CancellationToken cancellationToken = default)
    {
        var manufacturer = await _catalog.Manufacturers
            .FirstOrDefaultAsync(m => m.Id == command.Id, cancellationToken);
        if (manufacturer is null)
            return false;
        manufacturer.Rename(command.Name);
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
        await _catalog.SaveChangesAsync(cancellationToken);
        return true;
    }
}