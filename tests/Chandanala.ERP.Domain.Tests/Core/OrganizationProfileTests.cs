using Chandanala.ERP.Domain.Core;

namespace Chandanala.ERP.Domain.Tests.Core;

public sealed class OrganizationProfileTests
{
    private static readonly DateTimeOffset FixedUtc = new(2026, 12, 29, 5, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_WithFullPharmacyAndDistributionDetails_NormalizesAndPersistsFields()
    {
        var ownerId = Guid.NewGuid();
        var validTill = new DateOnly(2029, 3, 31);

        var profile = OrganizationProfile.Create(
            ownerUserId: ownerId,
            businessName: " Shaarada Pharma Distributors ",
            businessType: PharmacyBusinessType.RetailAndWholesale,
            ownerFullName: "Praveen Kumar",
            mobileNumber: "9876543210",
            email: "owner@shaaradapharma.in",
            addressLine1: "Main Road, Opp Hospital",
            city: "Hyderabad",
            state: "Telangana",
            pincode: "500001",
            createdAtUtc: FixedUtc,
            drugLicenceNo20B: "TG/HYD/20B/1234",
            drugLicenceNo21B: "TG/HYD/21B/5678",
            drugLicenceValidTill: validTill,
            gstin: "36abcde1234f1z5",
            panNumber: "abcde1234f",
            fssaiNumber: "12345678901234",
            registeredPharmacistName: "Dr. Rao",
            pharmacistRegistrationNo: "TSPCI-9988");

        Assert.Equal(ownerId, profile.OwnerUserId);
        Assert.Equal("Shaarada Pharma Distributors", profile.BusinessName);
        Assert.Equal(PharmacyBusinessType.RetailAndWholesale, profile.BusinessType);
        Assert.Equal("36ABCDE1234F1Z5", profile.Gstin);
        Assert.Equal("ABCDE1234F", profile.PanNumber);
        Assert.Equal("TG/HYD/20B/1234", profile.DrugLicenceNo20B);
        Assert.Equal("TG/HYD/21B/5678", profile.DrugLicenceNo21B);
        Assert.Equal(validTill, profile.DrugLicenceValidTill);
        Assert.Equal("12345678901234", profile.FssaiNumber);
        Assert.Equal("Dr. Rao", profile.RegisteredPharmacistName);
        Assert.Equal("TSPCI-9988", profile.PharmacistRegistrationNo);
    }

    [Fact]
    public void Create_WithInvalidGstinOrPanOrMissingRequired_ThrowsArgumentException()
    {
        var ownerId = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => OrganizationProfile.Create(
            ownerId, "Shop", PharmacyBusinessType.RetailPharmacy, "Owner", "9999999999",
            "a@b.com", "Addr", "City", "State", "500001", FixedUtc, gstin: "SHORT"));

        Assert.Throws<ArgumentException>(() => OrganizationProfile.Create(
            ownerId, "Shop", PharmacyBusinessType.RetailPharmacy, "Owner", "9999999999",
            "a@b.com", "Addr", "City", "State", "500001", FixedUtc, panNumber: "12345"));

        Assert.Throws<ArgumentException>(() => OrganizationProfile.Create(
            Guid.Empty, "Shop", PharmacyBusinessType.RetailPharmacy, "Owner", "9999999999",
            "a@b.com", "Addr", "City", "State", "500001", FixedUtc));

        Assert.Throws<ArgumentException>(() => OrganizationProfile.Create(
            ownerId, "", PharmacyBusinessType.RetailPharmacy, "Owner", "9999999999",
            "a@b.com", "Addr", "City", "State", "500001", FixedUtc));
    }
}
