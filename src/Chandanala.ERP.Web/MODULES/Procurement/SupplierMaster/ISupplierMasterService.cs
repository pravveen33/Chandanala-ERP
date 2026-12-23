using Chandanala.ERP.Domain.Procurement.Entities;

namespace Chandanala.ERP.Web.Modules.Procurement.SupplierMaster.Services;

public interface ISupplierMasterService
{
    Task<List<Supplier>> GetAllAsync();

    Task<Supplier?> GetByIdAsync(Guid id);

    Task CreateAsync(Supplier supplier);

    Task UpdateAsync(Supplier supplier);

    Task DeleteAsync(Guid id);
}