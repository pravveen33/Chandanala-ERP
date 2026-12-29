namespace Chandanala.ERP.Application.Operations.Sales;

public interface IInvoiceNumberGenerator
{
    Task<string> NextInvoiceNumberAsync(
        string prefix = "INV",
        DateOnly? date = null,
        CancellationToken cancellationToken = default);

    Task<string> NextFiscalYearInvoiceNumberAsync(
        string prefix = "SINV",
        DateOnly? date = null,
        CancellationToken cancellationToken = default);
}
