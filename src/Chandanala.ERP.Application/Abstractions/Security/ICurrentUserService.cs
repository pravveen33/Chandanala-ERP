namespace Chandanala.ERP.Application.Abstractions.Security;

public interface ICurrentUserService
{
    string? UserId { get; }
    string? UserName { get; }
    IReadOnlyCollection<string> Roles { get; }
    bool IsAuthenticated { get; }
    bool HasRole(string role);
}
