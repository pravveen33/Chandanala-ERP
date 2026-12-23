using Chandanala.ERP.Domain.Common.Base;
namespace Chandanala.ERP.Domain.Procurement.Entities;

public sealed class Supplier : AuditableEntity
{
    private Supplier() { }
    public string SupplierCode { get; private set; } = string.Empty;
    public string SupplierName { get; private set; } = string.Empty;
    public string? Gstin { get; private set; }
    public string? DrugLicenseNumber { get; private set; }
    public string? ContactPerson { get; private set; }
    public string? MobileNumber { get; private set; }
    public string? Email { get; private set; }
    public string? Address { get; private set; }
    public string? City { get; private set; }
    public string? State { get; private set; }
    public string? Pincode { get; private set; }
    public int CreditDays { get; private set; }
    public decimal CreditLimit { get; private set; }
    public bool IsActive { get; private set; } = true;
    public bool IsDeleted { get; private set; }
    public int CurrentVersion { get; private set; } = 1;
    // Mapped to PostgreSQL system column xmin in EF configuration
    public uint RowVersion { get; private set; }
    public static Supplier Create(
        string supplierCode,
        string supplierName,
        string? gstin = null,
        string? drugLicenseNumber = null,
        string? contactPerson = null,
        string? mobileNumber = null,
        string? email = null,
        string? address = null,
        string? city = null,
        string? state = null,
        string? pincode = null,
        int creditDays = 0,
        decimal creditLimit = 0m,
        bool isActive = true)
    {
        if (string.IsNullOrWhiteSpace(supplierCode))
            throw new ArgumentException("Supplier code is required.");
        if (string.IsNullOrWhiteSpace(supplierName))
            throw new ArgumentException("Supplier name is required.");
        return new Supplier
        {
            SupplierCode = supplierCode.Trim(),
            SupplierName = supplierName.Trim(),
            Gstin = gstin?.Trim(),
            DrugLicenseNumber = drugLicenseNumber?.Trim(),
            ContactPerson = contactPerson?.Trim(),
            MobileNumber = mobileNumber?.Trim(),
            Email = email?.Trim(),
            Address = address?.Trim(),
            City = city?.Trim(),
            State = state?.Trim(),
            Pincode = pincode?.Trim(),
            CreditDays = creditDays,
            CreditLimit = creditLimit,
            IsActive = isActive,
            CurrentVersion = 1
        };
    }
    public void UpdateDetails(
        string supplierName,
        string? gstin,
        string? drugLicenseNumber,
        string? contactPerson,
        string? mobileNumber,
        string? email,
        string? address,
        string? city,
        string? state,
        string? pincode,
        int creditDays,
        decimal creditLimit,
        bool isActive)
    {
        if (string.IsNullOrWhiteSpace(supplierName))
            throw new ArgumentException("Supplier name is required.");
        SupplierName = supplierName.Trim();
        Gstin = gstin?.Trim();
        DrugLicenseNumber = drugLicenseNumber?.Trim();
        ContactPerson = contactPerson?.Trim();
        MobileNumber = mobileNumber?.Trim();
        Email = email?.Trim();
        Address = address?.Trim();
        City = city?.Trim();
        State = state?.Trim();
        Pincode = pincode?.Trim();
        CreditDays = creditDays;
        CreditLimit = creditLimit;
        IsActive = isActive;
        CurrentVersion += 1;
    }
    public void SoftDelete()
    {
        IsDeleted = true;
        IsActive = false;
    }
}
