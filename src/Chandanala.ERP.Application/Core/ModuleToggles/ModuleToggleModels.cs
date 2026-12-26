using Chandanala.ERP.Domain.Core;

namespace Chandanala.ERP.Application.Core.ModuleToggles;

public sealed record SetModuleToggleRequest(
    string ModuleKey,
    bool IsEnabled,
    string Reason,
    string ChangedBy,
    string ApprovedBy,
    DateTimeOffset? EffectiveFromUtc = null);

public sealed record ModuleToggleDto(
    Guid Id,
    string ModuleKey,
    string DisplayName,
    ModuleToggleTier Tier,
    bool IsEnabled,
    IReadOnlyList<string> DependsOnKeys,
    int Version,
    DateTimeOffset UpdatedAtUtc);
