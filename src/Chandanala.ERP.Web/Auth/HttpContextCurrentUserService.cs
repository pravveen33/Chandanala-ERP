using System.Security.Claims;
using Chandanala.ERP.Application.Abstractions.Security;

namespace Chandanala.ERP.Web.Auth;

public sealed class HttpContextCurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpContextCurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
    }

    private ClaimsPrincipal? Principal => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public string? UserId => IsAuthenticated ? Principal?.FindFirstValue(ClaimTypes.NameIdentifier) : null;

    public string? UserName => IsAuthenticated
        ? Principal?.FindFirstValue(ClaimTypes.Name) ?? Principal?.Identity?.Name
        : null;

    public IReadOnlyCollection<string> Roles => IsAuthenticated && Principal is not null
        ? Principal.FindAll(ClaimTypes.Role)
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray()
        : Array.Empty<string>();

    public bool HasRole(string role)
        => IsAuthenticated
            && !string.IsNullOrWhiteSpace(role)
            && Roles.Contains(role.Trim(), StringComparer.OrdinalIgnoreCase);
}
