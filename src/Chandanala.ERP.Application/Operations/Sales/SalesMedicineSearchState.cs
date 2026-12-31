namespace Chandanala.ERP.Application.Operations.Sales;

public sealed record SalesMedicineSuggestion(
    Guid Id,
    string MedicineCode,
    string BrandName,
    string GenericName,
    string? HsnCode,
    decimal GstPercent);

/// <summary>
/// Pure state and ranking helper for the debounced /sales medicine autocomplete picker.
/// Prevents loading/rendering all catalog SKUs into a single HTML &lt;select&gt; element.
/// </summary>
public static class SalesMedicineSearchHelper
{
    public const int MinQueryLength = 2;
    public const int MaxSuggestions = 15;

    public static bool ShouldQuery(string? query) =>
        !string.IsNullOrWhiteSpace(query) && query.Trim().Length >= MinQueryLength;

    public static IReadOnlyList<SalesMedicineSuggestion> RankAndCap(
        IEnumerable<SalesMedicineSuggestion> candidates,
        string query,
        int maxResults = MaxSuggestions)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        if (!ShouldQuery(query) || maxResults <= 0)
            return [];

        var needle = query.Trim();
        var cap = Math.Min(maxResults, MaxSuggestions);

        return candidates
            .Where(c =>
                c.BrandName.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                c.GenericName.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                c.MedicineCode.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(c.HsnCode) && c.HsnCode.Contains(needle, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(c => c.BrandName.StartsWith(needle, StringComparison.OrdinalIgnoreCase))
            .ThenBy(c => c.BrandName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.MedicineCode, StringComparer.OrdinalIgnoreCase)
            .Take(cap)
            .ToList();
    }
}

public sealed class SalesMedicinePickerState
{
    public string Query { get; set; } = string.Empty;
    public Guid SelectedMedicineId { get; private set; } = Guid.Empty;
    public IReadOnlyList<SalesMedicineSuggestion> Suggestions { get; private set; } = [];
    public bool IsOpen { get; private set; }
    public int HighlightedIndex { get; private set; } = -1;

    public void UpdateQuery(string? value)
    {
        Query = value ?? string.Empty;
        if (!SalesMedicineSearchHelper.ShouldQuery(Query))
        {
            Suggestions = [];
            IsOpen = false;
            HighlightedIndex = -1;
        }
    }

    public void ApplyResults(IReadOnlyList<SalesMedicineSuggestion> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        Suggestions = results.Take(SalesMedicineSearchHelper.MaxSuggestions).ToList();
        IsOpen = SalesMedicineSearchHelper.ShouldQuery(Query);
        HighlightedIndex = Suggestions.Count > 0 ? 0 : -1;
    }

    public void MoveHighlight(int delta)
    {
        if (!IsOpen || Suggestions.Count == 0)
            return;

        if (HighlightedIndex < 0)
        {
            HighlightedIndex = 0;
            return;
        }

        var next = (HighlightedIndex + delta) % Suggestions.Count;
        HighlightedIndex = next < 0 ? Suggestions.Count - 1 : next;
    }

    public SalesMedicineSuggestion? SelectHighlighted()
    {
        if (!IsOpen || Suggestions.Count == 0)
            return null;

        var index = HighlightedIndex >= 0 && HighlightedIndex < Suggestions.Count ? HighlightedIndex : 0;
        var chosen = Suggestions[index];
        Select(chosen);
        return chosen;
    }

    public void Select(SalesMedicineSuggestion suggestion)
    {
        ArgumentNullException.ThrowIfNull(suggestion);
        SelectedMedicineId = suggestion.Id;
        Query = suggestion.BrandName;
        Suggestions = [];
        IsOpen = false;
        HighlightedIndex = -1;
    }

    /// <summary>
    /// Closes the suggestion dropdown on Escape without clearing the user's typed query.
    /// </summary>
    public void CloseKeepQuery()
    {
        IsOpen = false;
        HighlightedIndex = -1;
    }

    public void Clear()
    {
        Query = string.Empty;
        SelectedMedicineId = Guid.Empty;
        Suggestions = [];
        IsOpen = false;
        HighlightedIndex = -1;
    }
}
