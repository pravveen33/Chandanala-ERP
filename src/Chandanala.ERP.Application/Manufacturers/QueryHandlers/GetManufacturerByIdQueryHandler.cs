using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Manufacturers.DTOs;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Application.Manufacturers.QueryHandlers;

public sealed class GetManufacturerByIdQueryHandler
{
    private readonly ICatalogDbContext _catalog;
    public GetManufacturerByIdQueryHandler(ICatalogDbContext catalog)
    {
        _catalog = catalog;
    }
    public async Task<ManufacturerDto?> HandleAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await _catalog.Manufacturers
            .AsNoTracking()
            .Where(m => m.Id == id)
            .Select(m => new ManufacturerDto
            {
                Id = m.Id,
                Code = m.Code,
                Name = m.Name,
                ShortName = m.ShortName,
                LicenseNumber = m.LicenseNumber,
                GSTNumber = m.GSTNumber,
                ContactPerson = m.ContactPerson,
                Phone = m.Phone,
                Email = m.Email,
                Address = m.Address,
                City = m.City,
                State = m.State,
                Pincode = m.Pincode,
                IsActive = m.IsActive
            })
            .FirstOrDefaultAsync(cancellationToken);
    }
}