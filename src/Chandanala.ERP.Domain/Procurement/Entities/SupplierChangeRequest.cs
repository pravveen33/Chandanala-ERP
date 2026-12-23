using Chandanala.ERP.Domain.Common.Base;
namespace Chandanala.ERP.Domain.Procurement.Entities;

public static class SupplierChangeRequestStatus
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
}
public sealed class SupplierChangeRequest : AuditableEntity
{
    private SupplierChangeRequest() { }
    public Guid SupplierId { get; private set; }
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
    public bool IsActive { get; private set; }
    public string ChangedRegulatedFields { get; private set; } = string.Empty;
    public string Status { get; private set; } = SupplierChangeRequestStatus.Pending;
    public uint ExpectedRowVersion { get; private set; }
    public string RequestedBy { get; private set; } = "System";
    public DateTime RequestedAtUtc { get; private set; } = DateTime.UtcNow;
    public string? RequestReason { get; private set; }
    public string? ReviewedBy { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public string? ReviewNotes { get; private set; }
    public Supplier? Supplier { get; private set; }
    public static SupplierChangeRequest Create(
        Guid supplierId,
        string supplierCode,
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
        bool isActive,
        string changedRegulatedFields,
        uint expectedRowVersion,
        string requestedBy = "System",
        string? requestReason = null)
    {
        return new SupplierChangeRequest
        {
            SupplierId = supplierId,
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
            ChangedRegulatedFields = changedRegulatedFields.Trim(),
            Status = SupplierChangeRequestStatus.Pending,
            ExpectedRowVersion = expectedRowVersion,
            RequestedBy = string.IsNullOrWhiteSpace(requestedBy) ? "System" : requestedBy.Trim(),
            RequestedAtUtc = DateTime.UtcNow,
            RequestReason = requestReason?.Trim()
        };
    }
    public void Approve(string reviewedBy, string? notes = null)
    {
        if (Status != SupplierChangeRequestStatus.Pending)
            throw new InvalidOperationException($"Cannot approve request in status '{Status}'.");
        Status = SupplierChangeRequestStatus.Approved;
        ReviewedBy = string.IsNullOrWhiteSpace(reviewedBy) ? "System" : reviewedBy.Trim();
        ReviewedAtUtc = DateTime.UtcNow;
        ReviewNotes = notes?.Trim();
    }
    public void Reject(string reviewedBy, string? notes = null)
    {
        if (Status != SupplierChangeRequestStatus.Pending)
            throw new InvalidOperationException($"Cannot reject request in status '{Status}'.");
        Status = SupplierChangeRequestStatus.Rejected;
        ReviewedBy = string.IsNullOrWhiteSpace(reviewedBy) ? "System" : reviewedBy.Trim();
        ReviewedAtUtc = DateTime.UtcNow;
        ReviewNotes = notes?.Trim();
    }
}
