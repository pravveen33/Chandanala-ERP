using Chandanala.ERP.Domain.Common.Base;
namespace Chandanala.ERP.Domain.Medicines.Entities;

public sealed class Manufacturer : AuditableEntity
{
    private Manufacturer()
    {
    }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? ShortName { get; private set; }
    public string? LicenseNumber { get; private set; }
    public string? GSTNumber { get; private set; }
    public string? ContactPerson { get; private set; }
    public string? Phone { get; private set; }
    public string? Email { get; private set; }
    public string? Address { get; private set; }
    public string? City { get; private set; }
    public string? State { get; private set; }
    public string? Pincode { get; private set; }
    public bool IsActive { get; private set; }
    public static Manufacturer Create(
        string code,
        string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Manufacturer code is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Manufacturer name is required.");
        return new Manufacturer
        {
            Code = code.Trim(),
            Name = name.Trim(),
            IsActive = true
        };
    }
    public void UpdateContact(
        string? contactPerson,
        string? phone,
        string? email,
        string? address)
    {
        ContactPerson = contactPerson?.Trim();
        Phone = phone?.Trim();
        Email = email?.Trim();
        Address = address?.Trim();
    }
    public void UpdateDetails(
        string? shortName,
        string? licenseNumber,
        string? gstNumber,
        string? contactPerson,
        string? phone,
        string? email,
        string? address,
        string? city,
        string? state,
        string? pincode)
    {
        ShortName = shortName?.Trim();
        LicenseNumber = licenseNumber?.Trim();
        GSTNumber = gstNumber?.Trim();
        ContactPerson = contactPerson?.Trim();
        Phone = phone?.Trim();
        Email = email?.Trim();
        Address = address?.Trim();
        City = city?.Trim();
        State = state?.Trim();
        Pincode = pincode?.Trim();
    }
    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException(nameof(name));
        Name = name.Trim();
    }
    public void Activate() => IsActive = true;
    public void Deactivate() => IsActive = false;
}