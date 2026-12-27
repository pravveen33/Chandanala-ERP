namespace Chandanala.ERP.Application.Operations.Sales;

public interface IInvoiceNumberGenerator
{
    Task<string> NextInvoiceNumberAsync(
        string prefix = "INV",
        DateOnly? date = null,
        CancellationToken cancellationToken = default);
}
