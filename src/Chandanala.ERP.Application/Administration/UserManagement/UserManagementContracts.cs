namespace Chandanala.ERP.Application.Administration.UserManagement;

public sealed record RoleDto(
    Guid Id,
    string Name,
    string Description,
    bool IsActive);
public sealed record UserDto(
    Guid Id,
    string Username,
    bool IsActive,
    IReadOnlyList<Guid> AssignedRoleIds);
public sealed record UsersAndRoleMatrixDto(
    IReadOnlyList<UserDto> Users,
    IReadOnlyList<RoleDto> Roles);
public sealed record SaveUserCommand(
    Guid? Id,
    string Username,
    string? PasswordHash,
    bool IsActive,
    string PerformedBy = "System");
public sealed record AssignUserRolesCommand(
    Guid UserId,
    IReadOnlyCollection<Guid> RoleIds,
    string PerformedBy = "System");
public sealed record SetUserActiveStateCommand(
    Guid UserId,
    bool IsActive,
    string PerformedBy = "System");
