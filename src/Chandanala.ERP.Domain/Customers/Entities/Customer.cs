using System.Text.RegularExpressions;
using Chandanala.ERP.Domain.Common.ValueObjects;
using Chandanala.ERP.Domain.Customers.Enums;

namespace Chandanala.ERP.Domain.Customers.Entities;

public partial class Customer
{
    public const string DefaultTelanganaStateCode = "36";

    // Required by EF Core
    private Customer()
    {
        CustomerCode = string.Empty;
        FullName = string.Empty;
        PhoneNumber = null!;
        Email = null;
        Address = null;
        CreatedOn = default;
        IsActive = true;
        StateCode = DefaultTelanganaStateCode;
    }

    public Guid Id { get; private set; }

    public string CustomerCode { get; private set; }

    public string FullName { get; private set; }

    public CustomerType CustomerType { get; private set; } = CustomerType.Retail;

    public CustomerAccountType AccountType { get; private set; } = CustomerAccountType.Cash;

    public string? ContactPerson { get; private set; }

    public PhoneNumber PhoneNumber { get; private set; }

    public EmailAddress? Email { get; private set; }

    public string? Gstin { get; private set; }

    public string StateCode { get; private set; } = DefaultTelanganaStateCode;

    public string? DrugLicenseNumber { get; private set; }

    public DateOnly? DrugLicenseRetentionDueDate { get; private set; }

    public string? DrugLicenseDocumentPath { get; private set; }

    public Address? Address { get; private set; }

    public string? District { get; private set; }

    public string? DeliveryAddress { get; private set; }

    public decimal CreditLimit { get; private set; }

    public int PaymentTermsDays { get; private set; }

    public string? Remarks { get; private set; }

    public DateTime CreatedOn { get; private set; }

    public bool IsActive { get; private set; }

    public Customer(
        string customerCode,
        string fullName,
        PhoneNumber phoneNumber,
        EmailAddress? email = null,
        Address? address = null)
    {
        Id = Guid.NewGuid();
        CustomerCode = customerCode;
        FullName = fullName;
        PhoneNumber = phoneNumber;
        Email = email;
        Address = address;
        CreatedOn = DateTime.UtcNow;
        IsActive = true;
        CustomerType = CustomerType.Retail;
        AccountType = CustomerAccountType.Cash;
        StateCode = DefaultTelanganaStateCode;
    }

    public void UpdateProfile(
        CustomerType customerType,
        CustomerAccountType accountType,
        string fullName,
        string? contactPerson,
        PhoneNumber phoneNumber,
        EmailAddress? email,
        string? gstin,
        string? stateCode,
        string? drugLicenseNumber,
        DateOnly? drugLicenseRetentionDueDate,
        string? drugLicenseDocumentPath,
        Address? address,
        string? district,
        string? deliveryAddress,
        decimal creditLimit,
        int paymentTermsDays,
        string? remarks)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("Customer name is required.", nameof(fullName));

        if (creditLimit < 0m)
            throw new ArgumentOutOfRangeException(nameof(creditLimit), "Credit limit cannot be negative.");

        if (paymentTermsDays < 0)
            throw new ArgumentOutOfRangeException(nameof(paymentTermsDays), "Payment terms days cannot be negative.");

        var normalizedGstin = string.IsNullOrWhiteSpace(gstin)
            ? null
            : gstin.Trim().ToUpperInvariant();

        if (normalizedGstin is not null && !IsValidGstin(normalizedGstin))
            throw new ArgumentException("GSTIN must be a valid 15-character format.", nameof(gstin));

        CustomerType = customerType;
        AccountType = accountType;
        FullName = fullName.Trim();
        ContactPerson = string.IsNullOrWhiteSpace(contactPerson) ? null : contactPerson.Trim();
        PhoneNumber = phoneNumber;
        Email = email;
        Gstin = normalizedGstin;
        StateCode = DeriveStateCode(normalizedGstin, stateCode);
        DrugLicenseNumber = string.IsNullOrWhiteSpace(drugLicenseNumber) ? null : drugLicenseNumber.Trim();
        DrugLicenseRetentionDueDate = drugLicenseRetentionDueDate;
        DrugLicenseDocumentPath = string.IsNullOrWhiteSpace(drugLicenseDocumentPath) ? null : drugLicenseDocumentPath.Trim();
        Address = address;
        District = string.IsNullOrWhiteSpace(district) ? null : district.Trim();
        DeliveryAddress = string.IsNullOrWhiteSpace(deliveryAddress) ? null : deliveryAddress.Trim();
        CreditLimit = creditLimit;
        PaymentTermsDays = paymentTermsDays;
        Remarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim();
    }

    public static bool IsValidGstin(string? gstin)
    {
        if (string.IsNullOrWhiteSpace(gstin))
            return false;

        return GstinRegex().IsMatch(gstin.Trim().ToUpperInvariant());
    }

    public static string DeriveStateCode(string? gstin, string? fallbackStateCode = DefaultTelanganaStateCode)
    {
        if (!string.IsNullOrWhiteSpace(gstin))
        {
            var normalized = gstin.Trim().ToUpperInvariant();
            if (normalized.Length >= 2 && char.IsDigit(normalized[0]) && char.IsDigit(normalized[1]))
            {
                return normalized[..2];
            }
        }

        if (!string.IsNullOrWhiteSpace(fallbackStateCode))
        {
            var trimmed = fallbackStateCode.Trim();
            if (trimmed.Length == 2 && char.IsDigit(trimmed[0]) && char.IsDigit(trimmed[1]))
            {
                return trimmed;
            }
        }

        return DefaultTelanganaStateCode;
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public void Activate()
    {
        IsActive = true;
    }

    public void UpdateAddress(Address address)
    {
        Address = address;
    }

    public void UpdateEmail(EmailAddress email)
    {
        Email = email;
    }

    [GeneratedRegex(@"^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z]{1}[1-9A-Z]{1}Z[0-9A-Z]{1}$", RegexOptions.CultureInvariant)]
    private static partial Regex GstinRegex();
}
