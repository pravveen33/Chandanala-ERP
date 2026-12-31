using Chandanala.ERP.Application.Operations.Sales;

namespace Chandanala.ERP.Application.Tests.Operations;

public sealed class SalesMedicineSearchStateTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a")]
    public void RankAndCap_EmptyOrShortQuery_ReturnsEmpty(string query)
    {
        var items = new[]
        {
            new SalesMedicineSuggestion(Guid.NewGuid(), "RT-1", "Aptamil Premium", "Infant Formula", "1901", 18m)
        };

        Assert.False(SalesMedicineSearchHelper.ShouldQuery(query));
        Assert.Empty(SalesMedicineSearchHelper.RankAndCap(items, query));
    }

    [Fact]
    public void RankAndCap_CapsAtFifteenMatches_AndRanksPrefixFirst()
    {
        var candidates = new List<SalesMedicineSuggestion>
        {
            new(Guid.NewGuid(), "RT-0", "Super Para Tab", "Paracetamol", "3004", 12m)
        };

        for (var i = 1; i <= 50; i++)
        {
            candidates.Add(new SalesMedicineSuggestion(
                Guid.NewGuid(),
                $"RT-{i:D3}",
                $"Para Relief {i:D2}",
                "Paracetamol",
                "3004",
                12m));
        }

        var results = SalesMedicineSearchHelper.RankAndCap(candidates, "para", maxResults: 100);

        Assert.Equal(SalesMedicineSearchHelper.MaxSuggestions, results.Count);
        Assert.All(results, r => Assert.StartsWith("Para", r.BrandName, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void PickerState_KeyboardNavigation_Select_AndEscapeKeepQuery()
    {
        var med1 = new SalesMedicineSuggestion(Guid.NewGuid(), "RT-1", "Paracetamol 500", "Paracetamol", "3004", 12m);
        var med2 = new SalesMedicineSuggestion(Guid.NewGuid(), "RT-2", "Paracip 650", "Paracetamol", "3004", 12m);

        var state = new SalesMedicinePickerState();
        state.UpdateQuery("para");
        state.ApplyResults([med1, med2]);

        Assert.True(state.IsOpen);
        Assert.Equal(0, state.HighlightedIndex);

        state.MoveHighlight(1);
        Assert.Equal(1, state.HighlightedIndex);

        state.CloseKeepQuery();
        Assert.False(state.IsOpen);
        Assert.Equal("para", state.Query);

        state.ApplyResults([med1, med2]);
        state.MoveHighlight(1);
        var selected = state.SelectHighlighted();

        Assert.NotNull(selected);
        Assert.Equal(med2.Id, state.SelectedMedicineId);
        Assert.Equal("Paracip 650", state.Query);
        Assert.False(state.IsOpen);
    }
}
