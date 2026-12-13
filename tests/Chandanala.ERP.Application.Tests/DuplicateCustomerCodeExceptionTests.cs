using Chandanala.ERP.Application.Common.Exceptions;

namespace Chandanala.ERP.Application.Tests;

public sealed class DuplicateCustomerCodeExceptionTests
{
    [Fact]
    public void Constructor_WhenCustomerCodeIsProvided_UsesSpecificMessage()
    {
        var exception = new DuplicateCustomerCodeException("CUST-001");

        Assert.Equal("CUST-001", exception.CustomerCode);
        Assert.Equal("Customer 'CUST-001' already exists.", exception.Message);
        Assert.Null(exception.InnerException);
    }

    [Fact]
    public void Constructor_WhenCustomerCodeIsUnavailable_UsesGenericMessage()
    {
        var exception = new DuplicateCustomerCodeException();

        Assert.Null(exception.CustomerCode);
        Assert.Equal("A customer with the same code already exists.", exception.Message);
        Assert.Null(exception.InnerException);
    }
}
