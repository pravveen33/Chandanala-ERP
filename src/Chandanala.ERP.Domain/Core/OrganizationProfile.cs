namespace Chandanala.ERP.Domain.Core;

public enum PharmacyBusinessType
{
    RetailPharmacy = 1,
    WholesaleDistributor = 2,
    RetailAndWholesale = 3,
    HospitalPharmacy = 4,
    ClinicDispensary = 5
}

/// <summary>
/// Pharmacy / Distribution onboarding profile captured during Sign Up.
/// Stores licensing, tax, pharmacist, and address details linked to the Owner user.
/// </summary>
public sealed class OrganizationProfile
{
    private OrganizationProfile()
    {
    }

    public Guid Id { get; private set; }

    public Guid OwnerUserId { get; private set; }

    public string BusinessName { get; private set; } = string.Empty;

    public PharmacyBusinessType BusinessType { get; private set; }

    public string OwnerFullName { get; private set; } = string.Empty;

    public string MobileNumber { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string? DrugLicenceNo20B { get; private set; }

    public string? DrugLicenceNo21B { get; private set; }

    public DateOnly? DrugLicenceValidTill { get; private set; }

    public string? Gstin { get; private set; }

    public string? PanNumber { get; private set; }

    public string? FssaiNumber { get; private set; }

    public string? RegisteredPharmacistName { get; private set; }

    public string? PharmacistRegistrationNo { get; private set; }

    public string AddressLine1 { get; private set; } = string.Empty;

    public string City { get; private set; } = string.Empty;

    public string State { get; private set; } = string.Empty;

    public string Pincode { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    // Mapped to PostgreSQL system column xmin in EF configuration
    public uint RowVersion { get; private set; }

    public static OrganizationProfile Create(
        Guid ownerUserId,
        string businessName,
        PharmacyBusinessType businessType,
        string ownerFullName,
        string mobileNumber,
        string email,
        string addressLine1,
        string city,
        string state,
        string pincode,
        DateTimeOffset createdAtUtc,
        string? drugLicenceNo20B = null,
        string? drugLicenceNo21B = null,
        DateOnly? drugLicenceValidTill = null,
        string? gstin = null,
        string? panNumber = null,
        string? fssaiNumber = null,
        string? registeredPharmacistName = null,
        string? pharmacistRegistrationNo = null)
    {
        if (ownerUserId == Guid.Empty)
            throw new ArgumentException("OwnerUserId is required.", nameof(ownerUserId));
        if (string.IsNullOrWhiteSpace(businessName))
            throw new ArgumentException("BusinessName is required.", nameof(businessName));
        if (!Enum.IsDefined(businessType))
            throw new ArgumentOutOfRangeException(nameof(businessType), businessType, "Unsupported business type.");
        if (string.IsNullOrWhiteSpace(ownerFullName))
            throw new ArgumentException("OwnerFullName is required.", nameof(ownerFullName));
        if (string.IsNullOrWhiteSpace(mobileNumber))
            throw new ArgumentException("MobileNumber is required.", nameof(mobileNumber));
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required.", nameof(email));
        if (string.IsNullOrWhiteSpace(addressLine1))
            throw new ArgumentException("AddressLine1 is required.", nameof(addressLine1));
        if (string.IsNullOrWhiteSpace(city))
            throw new ArgumentException("City is required.", nameof(city));
        if (string.IsNullOrWhiteSpace(state))
            throw new ArgumentException("State is required.", nameof(state));
        if (string.IsNullOrWhiteSpace(pincode))
            throw new ArgumentException("Pincode is required.", nameof(pincode));

        var normalizedGstin = NormalizeOptionalUpper(gstin);
        if (normalizedGstin is not null && normalizedGstin.Length != 15)
            throw new ArgumentException("GSTIN must be exactly 15 characters when provided.", nameof(gstin));

        var normalizedPan = NormalizeOptionalUpper(panNumber);
        if (normalizedPan is not null && normalizedPan.Length != 10)
            throw new ArgumentException("PAN must be exactly 10 characters when provided.", nameof(panNumber));

        return new OrganizationProfile
        {
            Id = Guid.NewGuid(),
            OwnerUserId = ownerUserId,
            BusinessName = businessName.Trim(),
            BusinessType = businessType,
            OwnerFullName = ownerFullName.Trim(),
            MobileNumber = mobileNumber.Trim(),
            Email = email.Trim(),
            DrugLicenceNo20B = NormalizeOptional(drugLicenceNo20B),
            DrugLicenceNo21B = NormalizeOptional(drugLicenceNo21B),
            DrugLicenceValidTill = drugLicenceValidTill,
            Gstin = normalizedGstin,
            PanNumber = normalizedPan,
            FssaiNumber = NormalizeOptional(fssaiNumber),
            RegisteredPharmacistName = NormalizeOptional(registeredPharmacistName),
            PharmacistRegistrationNo = NormalizeOptional(pharmacistRegistrationNo),
            AddressLine1 = addressLine1.Trim(),
            City = city.Trim(),
            State = state.Trim(),
            Pincode = pincode.Trim(),
            CreatedAtUtc = createdAtUtc.ToUniversalTime()
        };
    }

    public void UpdateDetails(
        string businessName,
        PharmacyBusinessType businessType,
        string ownerFullName,
        string mobileNumber,
        string email,
        string addressLine1,
        string city,
        string state,
        string pincode,
        string? drugLicenceNo20B = null,
        string? drugLicenceNo21B = null,
        DateOnly? drugLicenceValidTill = null,
        string? gstin = null,
        string? panNumber = null,
        string? fssaiNumber = null,
        string? registeredPharmacistName = null,
        string? pharmacistRegistrationNo = null)
    {
        if (string.IsNullOrWhiteSpace(businessName))
            throw new ArgumentException("BusinessName is required.", nameof(businessName));
        if (!Enum.IsDefined(businessType))
            throw new ArgumentOutOfRangeException(nameof(businessType), businessType, "Unsupported business type.");
        if (string.IsNullOrWhiteSpace(ownerFullName))
            throw new ArgumentException("OwnerFullName is required.", nameof(ownerFullName));
        if (string.IsNullOrWhiteSpace(mobileNumber))
            throw new ArgumentException("MobileNumber is required.", nameof(mobileNumber));
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required.", nameof(email));
        if (string.IsNullOrWhiteSpace(addressLine1))
            throw new ArgumentException("AddressLine1 is required.", nameof(addressLine1));
        if (string.IsNullOrWhiteSpace(city))
            throw new ArgumentException("City is required.", nameof(city));
        if (string.IsNullOrWhiteSpace(state))
            throw new ArgumentException("State is required.", nameof(state));
        if (string.IsNullOrWhiteSpace(pincode))
            throw new ArgumentException("Pincode is required.", nameof(pincode));

        var normalizedGstin = NormalizeOptionalUpper(gstin);
        if (normalizedGstin is not null && normalizedGstin.Length != 15)
            throw new ArgumentException("GSTIN must be exactly 15 characters when provided.", nameof(gstin));

        var normalizedPan = NormalizeOptionalUpper(panNumber);
        if (normalizedPan is not null && normalizedPan.Length != 10)
            throw new ArgumentException("PAN must be exactly 10 characters when provided.", nameof(panNumber));

        BusinessName = businessName.Trim();
        BusinessType = businessType;
        OwnerFullName = ownerFullName.Trim();
        MobileNumber = mobileNumber.Trim();
        Email = email.Trim();
        DrugLicenceNo20B = NormalizeOptional(drugLicenceNo20B);
        DrugLicenceNo21B = NormalizeOptional(drugLicenceNo21B);
        DrugLicenceValidTill = drugLicenceValidTill;
        Gstin = normalizedGstin;
        PanNumber = normalizedPan;
        FssaiNumber = NormalizeOptional(fssaiNumber);
        RegisteredPharmacistName = NormalizeOptional(registeredPharmacistName);
        PharmacistRegistrationNo = NormalizeOptional(pharmacistRegistrationNo);
        AddressLine1 = addressLine1.Trim();
        City = city.Trim();
        State = state.Trim();
        Pincode = pincode.Trim();
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? NormalizeOptionalUpper(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToUpperInvariant();
}
