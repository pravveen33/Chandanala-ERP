using Chandanala.ERP.Application.Abstractions.Persistence;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Application.Manufacturers.CommandHandlers;

public sealed class DeactivateManufacturerCommandHandler
{
    private readonly ICatalogDbContext _catalog;
    public DeactivateManufacturerCommandHandler(ICatalogDbContext catalog)
    {
        _catalog = catalog;
    }
    public async Task<bool> HandleAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var manufacturer = await _catalog.Manufacturers
            .FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (manufacturer is null)
            return false;
        manufacturer.Deactivate();
        await _catalog.SaveChangesAsync(cancellationToken);
        return true;
    }
}