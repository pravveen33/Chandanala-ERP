using Chandanala.ERP.Web.Components.Shared;

namespace Chandanala.ERP.Web.Tests.Shared;

public sealed class UiPreferencesStateTests
{
    [Fact]
    public void Defaults_AreAllOffAndComfortableWithNoBodyClasses()
    {
        var state = new UiPreferencesState();

        Assert.False(state.ElderlyMode);
        Assert.False(state.HighContrast);
        Assert.Equal(UiPreferencesState.DensityComfortable, state.Density);
        Assert.False(state.IsCompact);
        Assert.Empty(state.GetBodyClasses());
    }

    [Fact]
    public void TogglingPreferences_ProducesExpectedBodyClasses()
    {
        var state = new UiPreferencesState();

        state.ToggleElderlyMode();
        Assert.Equal([UiPreferencesState.ClassElderly], state.GetBodyClasses());

        state.ToggleHighContrast();
        Assert.Equal(
            [UiPreferencesState.ClassElderly, UiPreferencesState.ClassHighContrast],
            state.GetBodyClasses());

        state.ToggleDensity();
        Assert.True(state.IsCompact);
        Assert.Equal(
            [UiPreferencesState.ClassElderly, UiPreferencesState.ClassHighContrast, UiPreferencesState.ClassDensityCompact],
            state.GetBodyClasses());

        state.ToggleDensity();
        Assert.False(state.IsCompact);
        Assert.DoesNotContain(UiPreferencesState.ClassDensityCompact, state.GetBodyClasses());
    }

    [Fact]
    public void Load_NormalizesUnknownDensityToComfortable()
    {
        var state = new UiPreferencesState();
        state.Load(new UiPreferencesDto(ElderlyMode: true, HighContrast: false, Density: "ultra-wide"));

        Assert.True(state.ElderlyMode);
        Assert.False(state.HighContrast);
        Assert.Equal(UiPreferencesState.DensityComfortable, state.Density);
        Assert.Equal([UiPreferencesState.ClassElderly], state.GetBodyClasses());
    }
}
