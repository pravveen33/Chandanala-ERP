namespace Chandanala.ERP.Web.Components.Shared;

public sealed record UiPreferencesDto(
    bool ElderlyMode,
    bool HighContrast,
    string Density);

public sealed class UiPreferencesState
{
    public const string DensityComfortable = "comfortable";
    public const string DensityCompact = "compact";

    public const string ClassElderly = "mode-elderly";
    public const string ClassHighContrast = "mode-high-contrast";
    public const string ClassDensityCompact = "density-compact";

    public bool ElderlyMode { get; private set; }

    public bool HighContrast { get; private set; }

    public string Density { get; private set; } = DensityComfortable;

    public bool IsCompact => string.Equals(Density, DensityCompact, StringComparison.OrdinalIgnoreCase);

    public void Load(UiPreferencesDto? prefs)
    {
        if (prefs is null)
            return;

        ElderlyMode = prefs.ElderlyMode;
        HighContrast = prefs.HighContrast;
        Density = string.Equals(prefs.Density, DensityCompact, StringComparison.OrdinalIgnoreCase)
            ? DensityCompact
            : DensityComfortable;
    }

    public void ToggleElderlyMode() => ElderlyMode = !ElderlyMode;

    public void ToggleHighContrast() => HighContrast = !HighContrast;

    public void ToggleDensity() => Density = IsCompact ? DensityComfortable : DensityCompact;

    public UiPreferencesDto ToDto() => new(ElderlyMode, HighContrast, Density);

    public IReadOnlyList<string> GetBodyClasses()
    {
        var classes = new List<string>(3);
        if (ElderlyMode)
            classes.Add(ClassElderly);
        if (HighContrast)
            classes.Add(ClassHighContrast);
        if (IsCompact)
            classes.Add(ClassDensityCompact);
        return classes;
    }
}
