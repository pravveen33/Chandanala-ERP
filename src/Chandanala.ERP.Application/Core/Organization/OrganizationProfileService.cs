using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Core;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Core.Organization;

public enum OrganizationProfileUpdateStatus
{
    Updated = 1,
    NotFound = 2,
    ValidationFailed = 3,
    ConcurrencyConflict = 4,
    DuplicateGstin = 5
}

public sealed record UpdateOrganizationProfileRequest(
    Guid ProfileId,
    uint ExpectedRowVersion,
    string BusinessName,
    PharmacyBusinessType BusinessType,
    string OwnerFullName,
    string MobileNumber,
    string Email,
    string AddressLine1,
    string City,
    string State,
    string Pincode,
    string? DrugLicenceNo20B = null,
    string? DrugLicenceNo21B = null,
    DateOnly? DrugLicenceValidTill = null,
    string? Gstin = null,
    string? PanNumber = null,
    string? FssaiNumber = null,
    string? RegisteredPharmacistName = null,
    string? PharmacistRegistrationNo = null);

public sealed record OrganizationProfileUpdateResult(
    OrganizationProfileUpdateStatus Status,
    OrganizationProfile? Profile,
    string? ErrorMessage);

public interface IOrganizationProfileService
{
    Task<OrganizationProfile?> GetCurrentProfileAsync(CancellationToken cancellationToken = default);

    Task<OrganizationProfileUpdateResult> UpdateProfileAsync(
        UpdateOrganizationProfileRequest request,
        CancellationToken cancellationToken = default);
}

public sealed class OrganizationProfileService : IOrganizationProfileService
{
    private readonly ICoreDbContext _coreDb;

    public OrganizationProfileService(ICoreDbContext coreDb)
    {
        ArgumentNullException.ThrowIfNull(coreDb);
        _coreDb = coreDb;
    }

    public Task<OrganizationProfile?> GetCurrentProfileAsync(CancellationToken cancellationToken = default) =>
        _coreDb.OrganizationProfiles
            .AsNoTracking()
            .OrderBy(p => p.CreatedAtUtc)
            .ThenBy(p => p.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<OrganizationProfileUpdateResult> UpdateProfileAsync(
        UpdateOrganizationProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var profile = await _coreDb.OrganizationProfiles
            .FirstOrDefaultAsync(p => p.Id == request.ProfileId, cancellationToken);

        if (profile is null)
        {
            return new OrganizationProfileUpdateResult(
                OrganizationProfileUpdateStatus.NotFound,
                null,
                "Organization profile was not found.");
        }

        if (profile.RowVersion != request.ExpectedRowVersion)
        {
            return new OrganizationProfileUpdateResult(
                OrganizationProfileUpdateStatus.ConcurrencyConflict,
                null,
                "This profile was modified by another session. Reload the latest details and try again.");
        }

        try
        {
            profile.UpdateDetails(
                businessName: request.BusinessName,
                businessType: request.BusinessType,
                ownerFullName: request.OwnerFullName,
                mobileNumber: request.MobileNumber,
                email: request.Email,
                addressLine1: request.AddressLine1,
                city: request.City,
                state: request.State,
                pincode: request.Pincode,
                drugLicenceNo20B: request.DrugLicenceNo20B,
                drugLicenceNo21B: request.DrugLicenceNo21B,
                drugLicenceValidTill: request.DrugLicenceValidTill,
                gstin: request.Gstin,
                panNumber: request.PanNumber,
                fssaiNumber: request.FssaiNumber,
                registeredPharmacistName: request.RegisteredPharmacistName,
                pharmacistRegistrationNo: request.PharmacistRegistrationNo);
        }
        catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException)
        {
            return new OrganizationProfileUpdateResult(
                OrganizationProfileUpdateStatus.ValidationFailed,
                null,
                ex.Message);
        }

        if (!string.IsNullOrEmpty(profile.Gstin))
        {
            var duplicateExists = await _coreDb.OrganizationProfiles
                .AsNoTracking()
                .AnyAsync(p => p.Id != profile.Id && p.Gstin == profile.Gstin, cancellationToken);

            if (duplicateExists)
            {
                return new OrganizationProfileUpdateResult(
                    OrganizationProfileUpdateStatus.DuplicateGstin,
                    null,
                    "Another organization profile is already registered with that GSTIN.");
            }
        }

        try
        {
            await _coreDb.SaveChangesAsync(cancellationToken);
            return new OrganizationProfileUpdateResult(
                OrganizationProfileUpdateStatus.Updated,
                profile,
                null);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new OrganizationProfileUpdateResult(
                OrganizationProfileUpdateStatus.ConcurrencyConflict,
                null,
                "This profile was modified by another session. Reload the latest details and try again.");
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            return new OrganizationProfileUpdateResult(
                OrganizationProfileUpdateStatus.DuplicateGstin,
                null,
                "Another organization profile is already registered with that GSTIN.");
        }
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        var inner = ex.InnerException;
        if (inner is null)
            return false;

        var sqlStateProp = inner.GetType().GetProperty("SqlState");
        var sqlState = sqlStateProp?.GetValue(inner) as string;
        return string.Equals(sqlState, "23505", StringComparison.Ordinal);
    }
}
