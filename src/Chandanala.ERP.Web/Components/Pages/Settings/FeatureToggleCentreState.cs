using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Core.ModuleToggles;
using Chandanala.ERP.Domain.Core;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Web.Components.Pages.Settings;

public sealed class FeatureToggleCentreState
{
    public IReadOnlyList<ModuleToggleDto> FoundationalToggles { get; private set; } = [];

    public IReadOnlyList<ModuleToggleDto> OperationalToggles { get; private set; } = [];

    public IReadOnlyList<ModuleToggleDto> OptionalToggles { get; private set; } = [];

    public IReadOnlyList<ModuleToggleAuditLog> AuditHistory { get; private set; } = [];

    public ModuleToggleDto? PendingToggle { get; private set; }

    public bool PendingTargetState { get; private set; }

    public string ChangedBy { get; set; } = string.Empty;

    public string ApprovedBy { get; set; } = string.Empty;

    public string Reason { get; set; } = string.Empty;

    public string? ErrorBanner { get; set; }

    public string? SuccessBanner { get; set; }

    public bool HasPendingChange => PendingToggle is not null;

    public static bool ShouldShowDocIntelLink(bool aiEnabled, bool docIntelEnabled)
        => aiEnabled && docIntelEnabled;

    public async Task LoadAsync(ICoreDbContext coreDb, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(coreDb);

        var rows = await coreDb.ModuleToggles
            .AsNoTracking()
            .OrderBy(t => t.Tier)
            .ThenBy(t => t.ModuleKey)
            .ToListAsync(ct);

        var dtos = rows
            .Select(t => new ModuleToggleDto(
                t.Id,
                t.ModuleKey,
                t.DisplayName,
                t.Tier,
                t.Tier == ModuleToggleTier.Foundational || t.IsEnabled,
                t.GetDependencyKeys(),
                t.Version,
                t.UpdatedAtUtc))
            .ToList();

        FoundationalToggles = dtos.Where(d => d.Tier == ModuleToggleTier.Foundational).ToList();
        OperationalToggles = dtos.Where(d => d.Tier == ModuleToggleTier.Operational).ToList();
        OptionalToggles = dtos.Where(d => d.Tier == ModuleToggleTier.Optional).ToList();

        AuditHistory = await coreDb.ModuleToggleAuditLogs
            .AsNoTracking()
            .OrderByDescending(l => l.ChangedAtUtc)
            .Take(20)
            .ToListAsync(ct);
    }

    public bool BeginToggleChange(ModuleToggleDto toggle, bool targetIsEnabled)
    {
        ArgumentNullException.ThrowIfNull(toggle);
        ErrorBanner = null;
        SuccessBanner = null;

        if (toggle.Tier == ModuleToggleTier.Foundational)
        {
            ErrorBanner = $"Foundational module '{toggle.ModuleKey}' is locked ON and cannot be toggled.";
            PendingToggle = null;
            return false;
        }

        if (toggle.IsEnabled == targetIsEnabled)
            return false;

        PendingToggle = toggle;
        PendingTargetState = targetIsEnabled;
        Reason = string.Empty;
        return true;
    }

    public void CancelPendingChange()
    {
        PendingToggle = null;
        Reason = string.Empty;
        ErrorBanner = null;
    }

    public async Task<bool> ConfirmToggleAsync(
        IModuleToggleService toggleService,
        ICoreDbContext coreDb,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(toggleService);
        ArgumentNullException.ThrowIfNull(coreDb);
        ErrorBanner = null;
        SuccessBanner = null;

        if (PendingToggle is null)
        {
            ErrorBanner = "No module toggle change is selected.";
            return false;
        }

        if (PendingToggle.Tier == ModuleToggleTier.Foundational)
        {
            ErrorBanner = $"Foundational module '{PendingToggle.ModuleKey}' is locked ON and cannot be toggled.";
            PendingToggle = null;
            return false;
        }

        if (string.IsNullOrWhiteSpace(ChangedBy))
        {
            ErrorBanner = "ChangedBy is required to update a module toggle.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(ApprovedBy))
        {
            ErrorBanner = "ApprovedBy is required to update a module toggle.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(Reason))
        {
            ErrorBanner = "Reason is required to update a module toggle.";
            return false;
        }

        try
        {
            var updated = await toggleService.SetEnabledAsync(
                new SetModuleToggleRequest(
                    PendingToggle.ModuleKey,
                    PendingTargetState,
                    Reason.Trim(),
                    ChangedBy.Trim(),
                    ApprovedBy.Trim()),
                ct);

            SuccessBanner = $"{updated.ModuleKey} is now {(updated.IsEnabled ? "ENABLED" : "DISABLED")} (v{updated.Version}).";
            PendingToggle = null;
            Reason = string.Empty;

            await LoadAsync(coreDb, ct);
            return true;
        }
        catch (Exception ex)
        {
            ErrorBanner = ex.Message;
            return false;
        }
    }
}
