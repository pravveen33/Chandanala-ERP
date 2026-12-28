using Chandanala.ERP.Domain.Common.ValueObjects;
using Chandanala.ERP.Domain.Customers.Entities;
using Chandanala.ERP.Domain.Customers.Enums;

namespace Chandanala.ERP.Domain.Tests;

public sealed class CustomerRetailWholesaleTests
{
    [Fact]
    public void Gstin_Validates15CharFormatAndDerivesStateCode()
    {
        Assert.True(Customer.IsValidGstin("36ABCDE1234F1Z5"));
        Assert.False(Customer.IsValidGstin("INVALID"));
        Assert.False(Customer.IsValidGstin("36ABCDE1234F1Z")); // 14 chars

        Assert.Equal("36", Customer.DeriveStateCode("36ABCDE1234F1Z5"));
        Assert.Equal("27", Customer.DeriveStateCode("27ABCDE1234F1Z5"));
        Assert.Equal("36", Customer.DeriveStateCode(null));
    }

    [Fact]
    public void UpdateProfile_RejectsInvalidGstinAndNegativeCreditOrTerms()
    {
        var customer = new Customer("CUST-0001", "Apollo Clinic", new PhoneNumber("9876543210"));

        Assert.Throws<ArgumentException>(() => customer.UpdateProfile(
            CustomerType.Wholesale, CustomerAccountType.Credit, "Apollo Clinic", "Dr. Rao",
            new PhoneNumber("9876543210"), null, "BADGSTIN", "36",
            null, null, null, null, null, null, 50000m, 30, null));

        Assert.Throws<ArgumentOutOfRangeException>(() => customer.UpdateProfile(
            CustomerType.Wholesale, CustomerAccountType.Credit, "Apollo Clinic", "Dr. Rao",
            new PhoneNumber("9876543210"), null, "36ABCDE1234F1Z5", "36",
            null, null, null, null, null, null, -1m, 30, null));

        Assert.Throws<ArgumentOutOfRangeException>(() => customer.UpdateProfile(
            CustomerType.Wholesale, CustomerAccountType.Credit, "Apollo Clinic", "Dr. Rao",
            new PhoneNumber("9876543210"), null, "36ABCDE1234F1Z5", "36",
            null, null, null, null, null, null, 50000m, -5, null));
    }

    [Fact]
    public void UpdateProfile_SetsWholesaleComplianceFieldsAndSummaryCountsWork()
    {
        var retail = new Customer("CUST-R1", "Walk-in Patient", new PhoneNumber("9000000001"));
        var wholesale = new Customer("CUST-W1", "Sri Sai Medicals", new PhoneNumber("9000000002"));
        wholesale.UpdateProfile(
            CustomerType.Wholesale, CustomerAccountType.Credit, "Sri Sai Medicals", "Ramesh",
            new PhoneNumber("9000000002"), new EmailAddress("orders@srisai.example"),
            "36abcde1234f1z5", null, "TS/WGL/20B/1234",
            new DateOnly(2031, 3, 31), "docs/dl/w1.pdf",
            new Address("Main Road", null, "Warangal", "Telangana", "506002"),
            "Warangal", "Godown Gate 2", 150000m, 30, "Preferred buyer");

        Assert.Equal("36ABCDE1234F1Z5", wholesale.Gstin);
        Assert.Equal("36", wholesale.StateCode);
        Assert.Equal(CustomerType.Wholesale, wholesale.CustomerType);
        Assert.Equal(CustomerAccountType.Credit, wholesale.AccountType);
        Assert.Equal(150000m, wholesale.CreditLimit);
        Assert.Equal(30, wholesale.PaymentTermsDays);

        var list = new[] { retail, wholesale };
        Assert.Equal(2, list.Length);
        Assert.Equal(1, list.Count(c => c.CustomerType == CustomerType.Retail));
        Assert.Equal(1, list.Count(c => c.CustomerType == CustomerType.Wholesale));
    }
}
