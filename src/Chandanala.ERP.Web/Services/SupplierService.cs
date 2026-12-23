using System.ComponentModel.DataAnnotations;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Administration.Entities;
using Chandanala.ERP.Domain.Procurement.Entities;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Web.Services;

public class SupplierService
{
    private const string ModuleName = "Supplier Master";
    private readonly IProcurementDbContext procurementDb;
    private readonly ICoreDbContext coreDb;
    private readonly ILogger<SupplierService> logger;
    public SupplierService(
        IProcurementDbContext procurementDb,
        ICoreDbContext coreDb,
        ILogger<SupplierService> logger)
    {
        this.procurementDb = procurementDb;
        this.coreDb = coreDb;
        this.logger = logger;
    }
    public async Task<List<Supplier>> GetAllAsync(CancellationToken ct = default)
    {
        try
        {
            return await procurementDb.Suppliers
                .AsNoTracking()
                .Where(s => !s.IsDeleted)
                .OrderBy(s => s.SupplierName)
                .ToListAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load suppliers");
            throw new SupplierServiceException("Could not load suppliers. Please refresh the page.", ex);
        }
    }
    public async Task<List<Supplier>> SearchAsync(string? searchText, CancellationToken ct = default)
    {
        try
        {
            var query = procurementDb.Suppliers
                .AsNoTracking()
                .Where(s => !s.IsDeleted);
            if (!string.IsNullOrWhiteSpace(searchText))
            {
                var term = searchText.Trim().ToLower();
                query = query.Where(s =>
                    s.SupplierCode.ToLower().Contains(term) ||
                    s.SupplierName.ToLower().Contains(term) ||
                    (s.ContactPerson != null && s.ContactPerson.ToLower().Contains(term)) ||
                    (s.MobileNumber != null && s.MobileNumber.ToLower().Contains(term)) ||
                    (s.Gstin != null && s.Gstin.ToLower().Contains(term)) ||
                    (s.City != null && s.City.ToLower().Contains(term)) ||
                    (s.State != null && s.State.ToLower().Contains(term)));
            }
            return await query
                .OrderBy(s => s.SupplierName)
                .ToListAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to search suppliers with text {SearchText}", searchText);
            throw new SupplierServiceException("Could not search suppliers. Please try again.", ex);
        }
    }
    public async Task<Supplier?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        try
        {
            return await procurementDb.Suppliers
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load supplier {SupplierId}", id);
            throw new SupplierServiceException("Could not load this supplier. Please try again.", ex);
        }
    }
    public async Task<List<SupplierChangeRequest>> GetPendingChangeRequestsAsync(CancellationToken ct = default)
    {
        try
        {
            return await procurementDb.SupplierChangeRequests
                .AsNoTracking()
                .Where(r => r.Status == SupplierChangeRequestStatus.Pending)
                .OrderByDescending(r => r.RequestedAtUtc)
                .ToListAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load pending supplier change requests");
            throw new SupplierServiceException("Could not load pending change requests. Please try again.", ex);
        }
    }
    public async Task<Supplier> CreateAsync(SupplierFormModel model, CancellationToken ct = default)
    {
        Normalize(model);
        await ValidateSupplierAsync(model, ct);
        try
        {
            var supplier = Supplier.Create(
                supplierCode: model.SupplierCode,
                supplierName: model.SupplierName,
                gstin: model.Gstin,
                drugLicenseNumber: model.DrugLicenseNumber,
                contactPerson: model.ContactPerson,
                mobileNumber: model.MobileNumber,
                email: model.Email,
                address: model.Address,
                city: model.City,
                state: model.State,
                pincode: model.Pincode,
                creditDays: model.CreditDays,
                creditLimit: model.CreditLimit,
                isActive: model.IsActive);
            procurementDb.Suppliers.Add(supplier);
            await procurementDb.SaveChangesAsync(ct);
            procurementDb.SupplierHistories.Add(SupplierHistory.SnapshotFrom(supplier, "System", "Initial creation"));
            await procurementDb.SaveChangesAsync(ct);
            await AddAuditAsync(supplier, AuditActions.Create, ct);
            return supplier;
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Database error while creating supplier {SupplierCode}", model.SupplierCode);
            throw new SupplierServiceException("Could not save this supplier. Please try again.", ex);
        }
        catch (Exception ex) when (ex is not SupplierValidationException)
        {
            logger.LogError(ex, "Failed to create supplier {SupplierCode}", model.SupplierCode);
            throw new SupplierServiceException("Something went wrong while saving this supplier. Please try again.", ex);
        }
    }
    public async Task UpdateAsync(SupplierFormModel model, CancellationToken ct = default)
    {
        Normalize(model);
        await ValidateSupplierAsync(model, ct);
        try
        {
            var existing = await procurementDb.Suppliers
                .FirstOrDefaultAsync(s => s.Id == model.Id && !s.IsDeleted, ct);
            if (existing is null)
            {
                throw new SupplierValidationException("Supplier was not found or has already been deleted.");
            }
            if (model.RowVersion != 0 && existing.RowVersion != model.RowVersion)
            {
                throw new SupplierValidationException("This supplier was modified by another user. Please refresh and try again.");
            }
            var changedRegulated = GetChangedRegulatedFields(existing, model);
            if (changedRegulated.Count > 0)
            {
                var changedList = string.Join(", ", changedRegulated);
                var request = SupplierChangeRequest.Create(
                    supplierId: existing.Id,
                    supplierCode: model.SupplierCode,
                    supplierName: model.SupplierName,
                    gstin: model.Gstin,
                    drugLicenseNumber: model.DrugLicenseNumber,
                    contactPerson: model.ContactPerson,
                    mobileNumber: model.MobileNumber,
                    email: model.Email,
                    address: model.Address,
                    city: model.City,
                    state: model.State,
                    pincode: model.Pincode,
                    creditDays: model.CreditDays,
                    creditLimit: model.CreditLimit,
                    isActive: model.IsActive,
                    changedRegulatedFields: changedList,
                    expectedRowVersion: model.RowVersion != 0 ? model.RowVersion : existing.RowVersion,
                    requestedBy: "System",
                    requestReason: $"Regulated field change: {changedList}");
                procurementDb.SupplierChangeRequests.Add(request);
                await procurementDb.SaveChangesAsync(ct);
                throw new SupplierApprovalRequiredException(request.Id, changedList);
            }
            procurementDb.SetOriginalRowVersion(existing, model.RowVersion != 0 ? model.RowVersion : existing.RowVersion);
            procurementDb.SupplierHistories.Add(SupplierHistory.SnapshotFrom(existing, "System", "Before update"));
            existing.UpdateDetails(
                supplierName: model.SupplierName,
                gstin: model.Gstin,
                drugLicenseNumber: model.DrugLicenseNumber,
                contactPerson: model.ContactPerson,
                mobileNumber: model.MobileNumber,
                email: model.Email,
                address: model.Address,
                city: model.City,
                state: model.State,
                pincode: model.Pincode,
                creditDays: model.CreditDays,
                creditLimit: model.CreditLimit,
                isActive: model.IsActive);
            await procurementDb.SaveChangesAsync(ct);
            await AddAuditAsync(existing, AuditActions.Update, ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(ex, "Concurrency conflict updating supplier {SupplierId}", model.Id);
            throw new SupplierValidationException("This supplier was modified by another user. Please refresh and try again.");
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Database error while updating supplier {SupplierId}", model.Id);
            throw new SupplierServiceException("Could not update this supplier. Please try again.", ex);
        }
        catch (Exception ex) when (ex is not SupplierValidationException and not SupplierApprovalRequiredException)
        {
            logger.LogError(ex, "Failed to update supplier {SupplierId}", model.Id);
            throw new SupplierServiceException("Something went wrong while updating this supplier. Please try again.", ex);
        }
    }
    public async Task ApproveChangeRequestAsync(Guid requestId, CancellationToken ct = default)
    {
        try
        {
            var request = await procurementDb.SupplierChangeRequests
                .FirstOrDefaultAsync(r => r.Id == requestId, ct);
            if (request is null)
            {
                throw new SupplierValidationException("Change request was not found.");
            }
            if (request.Status != SupplierChangeRequestStatus.Pending)
            {
                throw new SupplierValidationException($"This request has already been {request.Status.ToLowerInvariant()} and can't be approved.");
            }
            var supplier = await procurementDb.Suppliers
                .FirstOrDefaultAsync(s => s.Id == request.SupplierId && !s.IsDeleted, ct);
            if (supplier is null)
            {
                throw new SupplierValidationException("Supplier was not found or has already been deleted.");
            }
            procurementDb.SetOriginalRowVersion(supplier, request.ExpectedRowVersion);
            procurementDb.SupplierHistories.Add(SupplierHistory.SnapshotFrom(supplier, "System", $"Approved change request {request.Id}"));
            supplier.UpdateDetails(
                supplierName: request.SupplierName,
                gstin: request.Gstin,
                drugLicenseNumber: request.DrugLicenseNumber,
                contactPerson: request.ContactPerson,
                mobileNumber: request.MobileNumber,
                email: request.Email,
                address: request.Address,
                city: request.City,
                state: request.State,
                pincode: request.Pincode,
                creditDays: request.CreditDays,
                creditLimit: request.CreditLimit,
                isActive: request.IsActive);
            request.Approve("System", $"Applied to supplier version {supplier.CurrentVersion}");
            await procurementDb.SaveChangesAsync(ct);
            await AddAuditAsync(supplier, AuditActions.Update, ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(ex, "Concurrency conflict approving change request {RequestId}", requestId);
            throw new SupplierValidationException("The supplier record changed after this request was submitted. Please refresh and submit a new request.");
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Database error while approving change request {RequestId}", requestId);
            throw new SupplierServiceException("Could not approve this request. Please try again.", ex);
        }
        catch (Exception ex) when (ex is not SupplierValidationException)
        {
            logger.LogError(ex, "Failed to approve change request {RequestId}", requestId);
            throw new SupplierServiceException("Something went wrong while approving this request. Please try again.", ex);
        }
    }
    public async Task RejectChangeRequestAsync(Guid requestId, string reason, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new SupplierValidationException("A reason is required to reject a change request.");
        }
        try
        {
            var request = await procurementDb.SupplierChangeRequests
                .FirstOrDefaultAsync(r => r.Id == requestId, ct);
            if (request is null)
            {
                throw new SupplierValidationException("Change request was not found.");
            }
            if (request.Status != SupplierChangeRequestStatus.Pending)
            {
                throw new SupplierValidationException($"This request has already been {request.Status.ToLowerInvariant()} and can't be rejected.");
            }
            request.Reject("System", reason.Trim());
            await procurementDb.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Database error while rejecting change request {RequestId}", requestId);
            throw new SupplierServiceException("Could not reject this request. Please try again.", ex);
        }
        catch (Exception ex) when (ex is not SupplierValidationException)
        {
            logger.LogError(ex, "Failed to reject change request {RequestId}", requestId);
            throw new SupplierServiceException("Something went wrong while rejecting this request. Please try again.", ex);
        }
    }
    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        try
        {
            var supplier = await procurementDb.Suppliers
                .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, ct);
            if (supplier is null)
            {
                throw new SupplierValidationException("Supplier was not found or has already been deleted.");
            }
            var hasPurchases = await procurementDb.Purchases
                .AsNoTracking()
                .AnyAsync(p => p.SupplierId == id, ct);
            if (hasPurchases)
            {
                throw new SupplierValidationException("Cannot delete this supplier because purchases are recorded against it.");
            }
            supplier.SoftDelete();
            await procurementDb.SaveChangesAsync(ct);
            await AddAuditAsync(supplier, AuditActions.Delete, ct);
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Database error while deleting supplier {SupplierId}", id);
            throw new SupplierServiceException("Could not delete this supplier. Please try again.", ex);
        }
        catch (Exception ex) when (ex is not SupplierValidationException)
        {
            logger.LogError(ex, "Failed to delete supplier {SupplierId}", id);
            throw new SupplierServiceException("Something went wrong while deleting this supplier. Please try again.", ex);
        }
    }
    public async Task<bool> ExistsAsync(string supplierCode, Guid? excludeId = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(supplierCode))
        {
            return false;
        }
        var normalizedCode = supplierCode.Trim().ToLower();
        return await procurementDb.Suppliers
            .AsNoTracking()
            .AnyAsync(s => !s.IsDeleted
                && s.SupplierCode.ToLower() == normalizedCode
                && (!excludeId.HasValue || s.Id != excludeId.Value), ct);
    }
    private async Task ValidateSupplierAsync(SupplierFormModel model, CancellationToken ct)
    {
        var validationResults = new List<ValidationResult>();
        var validationContext = new ValidationContext(model);
        if (!Validator.TryValidateObject(model, validationContext, validationResults, true))
        {
            throw new SupplierValidationException(string.Join(" ", validationResults.Select(r => r.ErrorMessage)));
        }
        if (await ExistsAsync(model.SupplierCode, model.Id == Guid.Empty ? null : model.Id, ct))
        {
            throw new SupplierValidationException("A supplier with this Supplier Code already exists.");
        }
    }
    private async Task AddAuditAsync(Supplier supplier, string action, CancellationToken ct)
    {
        coreDb.AuditLogs.Add(AuditLog.Create(
            module: ModuleName,
            entityName: nameof(Supplier),
            entityId: supplier.Id.ToString(),
            action: action,
            details: $"{supplier.SupplierCode} - {supplier.SupplierName}"));
        await coreDb.SaveChangesAsync(ct);
    }
    private static void Normalize(SupplierFormModel model)
    {
        model.SupplierCode = NormalizeRequired(model.SupplierCode).ToUpperInvariant();
        model.SupplierName = NormalizeRequired(model.SupplierName);
        model.Gstin = NormalizeOptional(model.Gstin)?.ToUpperInvariant();
        model.DrugLicenseNumber = NormalizeOptional(model.DrugLicenseNumber);
        model.ContactPerson = NormalizeOptional(model.ContactPerson);
        model.MobileNumber = NormalizeOptional(model.MobileNumber);
        model.Email = NormalizeOptional(model.Email);
        model.Address = NormalizeOptional(model.Address);
        model.City = NormalizeOptional(model.City);
        model.State = NormalizeOptional(model.State);
        model.Pincode = NormalizeOptional(model.Pincode);
    }
    private static string NormalizeRequired(string? value) => value?.Trim() ?? string.Empty;
    private static string? NormalizeOptional(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }
    private static List<string> GetChangedRegulatedFields(Supplier existing, SupplierFormModel proposed)
    {
        var changed = new List<string>();
        if (!string.Equals(existing.Gstin, proposed.Gstin, StringComparison.Ordinal))
        {
            changed.Add("GSTIN");
        }
        if (!string.Equals(existing.DrugLicenseNumber, proposed.DrugLicenseNumber, StringComparison.Ordinal))
        {
            changed.Add("Drug License Number");
        }
        return changed;
    }
}
public class SupplierFormModel
{
    public Guid Id { get; set; }
    [Required] public string SupplierCode { get; set; } = string.Empty;
    [Required] public string SupplierName { get; set; } = string.Empty;
    public string? Gstin { get; set; }
    public string? DrugLicenseNumber { get; set; }
    public string? ContactPerson { get; set; }
    public string? MobileNumber { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Pincode { get; set; }
    public int CreditDays { get; set; }
    public decimal CreditLimit { get; set; }
    public bool IsActive { get; set; } = true;
    public int CurrentVersion { get; set; } = 1;
    public uint RowVersion { get; set; }
    public static SupplierFormModel FromEntity(Supplier s) => new()
    {
        Id = s.Id,
        SupplierCode = s.SupplierCode,
        SupplierName = s.SupplierName,
        Gstin = s.Gstin,
        DrugLicenseNumber = s.DrugLicenseNumber,
        ContactPerson = s.ContactPerson,
        MobileNumber = s.MobileNumber,
        Email = s.Email,
        Address = s.Address,
        City = s.City,
        State = s.State,
        Pincode = s.Pincode,
        CreditDays = s.CreditDays,
        CreditLimit = s.CreditLimit,
        IsActive = s.IsActive,
        CurrentVersion = s.CurrentVersion,
        RowVersion = s.RowVersion
    };
}
public class SupplierValidationException : Exception
{
    public SupplierValidationException(string message) : base(message) { }
}
public class SupplierServiceException : Exception
{
    public SupplierServiceException(string message, Exception innerException) : base(message, innerException) { }
}
public class SupplierApprovalRequiredException : Exception
{
    public Guid RequestId { get; }
    public string ChangedFields { get; }
    public SupplierApprovalRequiredException(Guid requestId, string changedFields)
        : base($"This change touches regulated field(s) ({changedFields}) and requires approval before it takes effect.")
    {
        RequestId = requestId;
        ChangedFields = changedFields;
    }
}
