using Chandanala.ERP.Domain.Medicines.Entities;
namespace Chandanala.ERP.Domain.Tests;

public sealed class ManufacturerTests
{
    [Fact]
    public void UpdateDetails_TrimsAndAssignsComplianceAndAddressFields()
    {
        var manufacturer = Manufacturer.Create(" MFG-001 ", " Acme Pharma ");
        manufacturer.UpdateDetails(
            shortName: " ACME ",
            licenseNumber: " DL-TS-12345 ",
            gstNumber: " 36ABCDE1234F1Z5 ",
            contactPerson: " Ravi Kumar ",
            phone: " 9876543210 ",
            email: " orders@acmepharma.example ",
            address: " 12-3 Main Road ",
            city: " Warangal ",
            state: " Telangana ",
            pincode: " 506002 ");
        Assert.Equal("MFG-001", manufacturer.Code);
        Assert.Equal("Acme Pharma", manufacturer.Name);
        Assert.Equal("ACME", manufacturer.ShortName);
        Assert.Equal("DL-TS-12345", manufacturer.LicenseNumber);
        Assert.Equal("36ABCDE1234F1Z5", manufacturer.GSTNumber);
        Assert.Equal("Ravi Kumar", manufacturer.ContactPerson);
        Assert.Equal("9876543210", manufacturer.Phone);
        Assert.Equal("orders@acmepharma.example", manufacturer.Email);
        Assert.Equal("12-3 Main Road", manufacturer.Address);
        Assert.Equal("Warangal", manufacturer.City);
        Assert.Equal("Telangana", manufacturer.State);
        Assert.Equal("506002", manufacturer.Pincode);
        Assert.True(manufacturer.IsActive);
    }
}