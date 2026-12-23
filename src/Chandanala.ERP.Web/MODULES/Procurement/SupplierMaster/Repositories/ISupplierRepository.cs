using Chandanala.ERP.Domain.Procurement.Entities;

namespace Chandanala.ERP.Web.Modules.Procurement.SupplierMaster.Repositories;

public interface ISupplierRepository
{
    Task<List<Supplier>> GetAllAsync();

    Task<Supplier?> GetByIdAsync(Guid id);

    Task<Supplier?> GetByCodeAsync(string supplierCode);

    Task AddAsync(Supplier supplier);

    Task UpdateAsync(Supplier supplier);

    Task DeleteAsync(Guid id);

    Task<bool> ExistsAsync(string supplierCode);
}