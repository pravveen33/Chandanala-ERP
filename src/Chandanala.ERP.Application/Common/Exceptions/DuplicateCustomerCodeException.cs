namespace Chandanala.ERP.Application.Common.Exceptions;

public sealed class DuplicateCustomerCodeException : Exception
{
    public DuplicateCustomerCodeException(
        string? customerCode = null,
        Exception? innerException = null)
        : base(
            string.IsNullOrWhiteSpace(customerCode)
                ? "A customer with the same code already exists."
                : $"Customer '{customerCode}' already exists.",
            innerException)
    {
        CustomerCode = customerCode;
    }

    public string? CustomerCode { get; }
}
