namespace Chandanala.ERP.Application.DocIntel.Suppliers;

public enum CreateAndLinkSupplierStatus
{
    CreatedAndLinked,
    DuplicateGstinConflict,
    Forbidden,
    NotFound,
    ValidationFailed
}

public sealed record CreateAndLinkSupplierCommand(
    Guid ProposalId,
    string Name,
    string Gstin,
    string? DrugLicenseNo = null,
    string? Phone = null);

public sealed record CreateAndLinkSupplierResult(
    CreateAndLinkSupplierStatus Status,
    Guid? SupplierId,
    string? SupplierCode,
    string? ExistingSupplierName,
    string? NormalizedGstin,
    string? StateCode,
    string? Message);

public sealed record SupplierLookupItem(
    Guid Id,
    string SupplierCode,
    string SupplierName,
    string? Gstin,
    string? DrugLicenseNumber,
    string? MobileNumber);

public sealed record SupplierActorContext(
    Guid? UserId,
    string? UserName,
    string? Role);

public interface ISupplierLinkActorAccessor
{
    Task<SupplierActorContext> GetCurrentActorAsync(CancellationToken ct = default);
}

public interface ICreateAndLinkSupplierService
{
    Task<CreateAndLinkSupplierResult> ExecuteAsync(
        CreateAndLinkSupplierCommand command,
        CancellationToken ct = default);

    Task<CreateAndLinkSupplierResult> LinkExistingAsync(
        Guid proposalId,
        Guid existingSupplierId,
        CancellationToken ct = default);

    Task<IReadOnlyList<SupplierLookupItem>> SearchExistingSuppliersAsync(
        string? query,
        CancellationToken ct = default);
}

public static class CreateAndLinkSupplierAuthorization
{
    private static readonly HashSet<string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Admin",
        "Pharmacist"
    };

    public static bool CanCreateOrLink(string? role) =>
        !string.IsNullOrWhiteSpace(role) && AllowedRoles.Contains(role.Trim());
}
