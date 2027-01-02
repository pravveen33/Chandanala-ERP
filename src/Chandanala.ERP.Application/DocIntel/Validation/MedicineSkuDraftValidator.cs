using System.Text.RegularExpressions;

namespace Chandanala.ERP.Application.DocIntel.Validation;

public sealed record MedicineSkuDraftInput(
    string? Name,
    string? HsnCode,
    decimal GstPercent,
    int PackSize,
    decimal? Mrp,
    string? DrugSchedule,
    bool ScheduleConfirmed,
    string? Manufacturer = null,
    string? GenericName = null,
    string? Barcode = null);

public sealed record MedicineSkuValidationResult(
    bool IsValid,
    string? NormalizedName,
    string? NormalizedHsnCode,
    decimal GstPercent,
    int PackSize,
    decimal? Mrp,
    string? NormalizedSchedule,
    string? NormalizedManufacturer,
    string? NormalizedGenericName,
    string? NormalizedBarcode,
    IReadOnlyList<string> Errors);

/// <summary>
/// Pure, zero-dependency deterministic validator for inline Medicine SKU creation from OCR review.
/// Uses <see cref="decimal"/> exclusively (no float/double) and requires explicit ScheduleConfirmed=true.
/// </summary>
public static partial class MedicineSkuDraftValidator
{
    public const int MaxNameLength = 200;
    public const int MaxBarcodeLength = 20;

    public static readonly IReadOnlySet<decimal> AllowedGstSlabs = new HashSet<decimal>
    {
        0m,
        5m,
        12m,
        18m,
        28m
    };

    public static readonly IReadOnlySet<string> AllowedSchedules = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "None",
        "H",
        "H1",
        "X"
    };

    [GeneratedRegex(@"^[0-9]+$", RegexOptions.CultureInvariant)]
    private static partial Regex DigitsOnlyRegex();

    public static MedicineSkuValidationResult Validate(MedicineSkuDraftInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var errors = new List<string>();

        var name = NullIfBlank(input.Name);
        if (name is null)
        {
            errors.Add("Medicine name is required.");
        }
        else if (name.Length > MaxNameLength)
        {
            errors.Add($"Medicine name cannot exceed {MaxNameLength} characters.");
        }

        var hsn = NullIfBlank(input.HsnCode);
        if (hsn is null)
        {
            errors.Add("HSN code is required (4, 6, or 8 digits).");
        }
        else if (!DigitsOnlyRegex().IsMatch(hsn))
        {
            errors.Add($"HSN code '{hsn}' must contain digits only (check for OCR letter swaps like O/0, S/5, B/8).");
        }
        else if (hsn.Length is not (4 or 6 or 8))
        {
            errors.Add($"HSN code '{hsn}' must be 4, 6, or 8 digits (got {hsn.Length}).");
        }

        var gst = Math.Round(input.GstPercent, 2, MidpointRounding.AwayFromZero);
        if (!AllowedGstSlabs.Contains(gst))
        {
            errors.Add($"GST {gst:0.##}% is invalid. Allowed slabs: 0%, 5%, 12%, 18%, 28%.");
        }

        if (input.PackSize < 1)
        {
            errors.Add("PackSize / UnitsPerStrip must be a positive integer (>= 1).");
        }

        decimal? mrp = input.Mrp.HasValue
            ? Math.Round(input.Mrp.Value, 2, MidpointRounding.AwayFromZero)
            : null;
        if (mrp.HasValue && mrp.Value < 0m)
        {
            errors.Add("MRP cannot be negative.");
        }

        var rawSchedule = NullIfBlank(input.DrugSchedule);
        string? normalizedSchedule = null;
        if (rawSchedule is null || !AllowedSchedules.Contains(rawSchedule))
        {
            errors.Add("DrugSchedule must be one of: None, H, H1, X.");
        }
        else
        {
            normalizedSchedule = rawSchedule.Equals("None", StringComparison.OrdinalIgnoreCase)
                ? "None"
                : rawSchedule.ToUpperInvariant();
        }

        if (!input.ScheduleConfirmed)
        {
            errors.Add("Explicit verification required: confirm HSN, GST%, and Schedule marking on the bill.");
        }

        var barcode = NullIfBlank(input.Barcode);
        if (barcode is not null && barcode.Length > MaxBarcodeLength)
        {
            errors.Add($"Barcode cannot exceed {MaxBarcodeLength} characters.");
        }

        return new MedicineSkuValidationResult(
            IsValid: errors.Count == 0,
            NormalizedName: name,
            NormalizedHsnCode: hsn,
            GstPercent: gst,
            PackSize: input.PackSize,
            Mrp: mrp,
            NormalizedSchedule: normalizedSchedule,
            NormalizedManufacturer: NullIfBlank(input.Manufacturer),
            NormalizedGenericName: NullIfBlank(input.GenericName),
            NormalizedBarcode: barcode,
            Errors: errors);
    }

    public static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
