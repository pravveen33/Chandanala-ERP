namespace Chandanala.ERP.Application.Reporting;

public interface ISalesStatementQueryService
{
    Task<IReadOnlyList<ProductSalesStatementRow>> GetProductWiseAsync(
        SalesStatementFilter filter,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CompanySalesStatementRow>> GetCompanyWiseAsync(
        SalesStatementFilter filter,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SupplierSalesStatementRow>> GetSupplierWiseAsync(
        SalesStatementFilter filter,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DoctorSalesStatementRow>> GetDoctorWiseAsync(
        SalesStatementFilter filter,
        CancellationToken cancellationToken = default);
}
