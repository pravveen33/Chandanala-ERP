using System.Security.Claims;
using Chandanala.ERP.Domain.Compliance.Security;

namespace Chandanala.ERP.Application.Compliance.Dispensing;

public sealed record DispensingActorContext(
    bool IsAuthenticated,
    Guid? UserId,
    string UserName,
    IReadOnlyList<string> Roles,
    string EffectiveRole,
    bool CanApproveDispensing,
    Guid? VerifiedByPharmacistId)
{
    public static DispensingActorContext Unauthenticated { get; } = new(
        IsAuthenticated: false,
        UserId: null,
        UserName: string.Empty,
        Roles: [],
        EffectiveRole: string.Empty,
        CanApproveDispensing: false,
        VerifiedByPharmacistId: null);

    public static DispensingActorContext FromPrincipal(ClaimsPrincipal? principal)
    {
        if (principal?.Identity is not { IsAuthenticated: true })
        {
            return Unauthenticated;
        }

        var idClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        Guid? userId = Guid.TryParse(idClaim, out var parsedId) && parsedId != Guid.Empty
            ? parsedId
            : null;

        var userName = principal.FindFirst(ClaimTypes.Name)?.Value?.Trim()
                       ?? principal.Identity.Name?.Trim()
                       ?? string.Empty;

        var roles = principal.FindAll(ClaimTypes.Role)
            .Select(c => c.Value?.Trim())
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var approvingRole = roles.FirstOrDefault(r =>
            PharmacyRoles.GetPermissionsForRole(r).Contains(CompliancePermissions.DispensingApprove));

        var canApprove = approvingRole is not null && userId.HasValue;
        var effectiveRole = approvingRole ?? roles.FirstOrDefault() ?? string.Empty;

        return new DispensingActorContext(
            IsAuthenticated: true,
            UserId: userId,
            UserName: userName,
            Roles: roles,
            EffectiveRole: effectiveRole,
            CanApproveDispensing: canApprove,
            VerifiedByPharmacistId: canApprove ? userId : null);
    }
}
