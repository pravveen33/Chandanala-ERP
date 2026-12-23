using Chandanala.ERP.Domain.Common.Base;
namespace Chandanala.ERP.Domain.Procurement.Entities;

public sealed class SupplierHistory : AuditableEntity
{
    private SupplierHistory() { }
    public Guid SupplierId { get; private set; }
    public int VersionNumber { get; private set; }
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
    public DateTime ChangedAtUtc { get; private set; } = DateTime.UtcNow;
    public string ChangedBy { get; private set; } = "System";
    public string? Reason { get; private set; }
    public Supplier? Supplier { get; private set; }
    public static SupplierHistory SnapshotFrom(Supplier supplier, string changedBy = "System", string? reason = null)
    {
        return new SupplierHistory
        {
            SupplierId = supplier.Id,
            VersionNumber = supplier.CurrentVersion,
            SupplierCode = supplier.SupplierCode,
            SupplierName = supplier.SupplierName,
            Gstin = supplier.Gstin,
            DrugLicenseNumber = supplier.DrugLicenseNumber,
            ContactPerson = supplier.ContactPerson,
            MobileNumber = supplier.MobileNumber,
            Email = supplier.Email,
            Address = supplier.Address,
            City = supplier.City,
            State = supplier.State,
            Pincode = supplier.Pincode,
            CreditDays = supplier.CreditDays,
            CreditLimit = supplier.CreditLimit,
            IsActive = supplier.IsActive,
            ChangedAtUtc = DateTime.UtcNow,
            ChangedBy = string.IsNullOrWhiteSpace(changedBy) ? "System" : changedBy.Trim(),
            Reason = reason?.Trim()
        };
    }
}
