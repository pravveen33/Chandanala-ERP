namespace Chandanala.ERP.Application.Core.ModuleToggles;

public interface IModuleToggleService
{
    Task<bool> IsEnabledAsync(string moduleKey, CancellationToken ct = default);

    Task EnsureEnabledAsync(string moduleKey, CancellationToken ct = default);

    Task<ModuleToggleDto> SetEnabledAsync(SetModuleToggleRequest request, CancellationToken ct = default);
}
