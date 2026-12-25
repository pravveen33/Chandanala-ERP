using System.Globalization;
using System.Text.RegularExpressions;
using Chandanala.ERP.Application.DocIntel.Models;
using Chandanala.ERP.Domain.DocIntel.Entities;
using Chandanala.ERP.Domain.DocIntel.Enums;

namespace Chandanala.ERP.Application.DocIntel.Mappers;

internal static partial class OcrParsingHelper
{
    private static readonly string[] IndianDateFormats =
    [
        "dd/MM/yyyy",
        "d/M/yyyy",
        "dd-MM-yyyy",
        "d-M-yyyy",
        "yyyy-MM-dd",
        "dd MMM yyyy",
        "d MMM yyyy"
    ];

    [GeneratedRegex(@"\b\d{2}[A-Z]{5}\d{4}[A-Z]{1}[A-Z\d]{1}Z[A-Z\d]{1}\b", RegexOptions.IgnoreCase)]
    internal static partial Regex GstinRegex();

    [GeneratedRegex(@"(?:\d{1,2}[/-]\d{1,2}[/-]\d{4}|\d{4}-\d{2}-\d{2}|\d{1,2}\s+[A-Za-z]{3}\s+\d{4})")]
    internal static partial Regex DateRegex();

    [GeneratedRegex(@"(?:₹|Rs\.?|INR)?\s*([0-9][0-9,]*\.?\d{0,2})", RegexOptions.IgnoreCase)]
    internal static partial Regex CurrencyRegex();

    internal static (string? OriginalText, string? ValuePart, OcrTextBlock? Block) ExtractLabeledField(
        IReadOnlyList<OcrTextBlock> blocks,
        params string[] labels)
    {
        foreach (var block in blocks)
        {
            if (string.IsNullOrWhiteSpace(block.Text))
                continue;

            var lines = block.Text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var line in lines)
            {
                foreach (var label in labels)
                {
                    if (!line.StartsWith(label, StringComparison.OrdinalIgnoreCase))
                        continue;

                    var remainder = line[label.Length..].TrimStart();
                    if (remainder.StartsWith(':') || remainder.StartsWith('-') || remainder.StartsWith('='))
                    {
                        remainder = remainder[1..].Trim();
                    }

                    return (line, string.IsNullOrWhiteSpace(remainder) ? null : remainder, block);
                }
            }
        }

        return (null, null, null);
    }

    internal static ExtractedField<string?> ExtractStringField(
        string fieldName,
        IReadOnlyList<OcrTextBlock> blocks,
        params string[] labels)
    {
        var (original, value, block) = ExtractLabeledField(blocks, labels);
        if (block is null)
            return ExtractedField<string?>.Missing(fieldName);

        if (string.IsNullOrWhiteSpace(value))
            return ExtractedField<string?>.Unreadable(fieldName, original, block.Confidence, block.BlockId);

        return new ExtractedField<string?>(
            fieldName,
            original,
            value.Trim(),
            block.Confidence,
            block.BlockId,
            FieldValidationStatus.Valid);
    }

    internal static ExtractedField<DateOnly?> ExtractDateField(
        string fieldName,
        IReadOnlyList<OcrTextBlock> blocks,
        params string[] labels)
    {
        var (original, value, block) = ExtractLabeledField(blocks, labels);
        if (block is null)
            return ExtractedField<DateOnly?>.Missing(fieldName);

        if (TryParseIndianDate(value, out var date))
        {
            return new ExtractedField<DateOnly?>(
                fieldName,
                original,
                date,
                block.Confidence,
                block.BlockId,
                FieldValidationStatus.Valid);
        }

        return ExtractedField<DateOnly?>.Unreadable(fieldName, original, block.Confidence, block.BlockId);
    }

    internal static ExtractedField<decimal?> ExtractCurrencyField(
        string fieldName,
        IReadOnlyList<OcrTextBlock> blocks,
        params string[] labels)
    {
        var (original, value, block) = ExtractLabeledField(blocks, labels);
        if (block is null)
            return ExtractedField<decimal?>.Missing(fieldName);

        if (TryParseIndianCurrency(value, out var amount))
        {
            return new ExtractedField<decimal?>(
                fieldName,
                original,
                amount,
                block.Confidence,
                block.BlockId,
                FieldValidationStatus.Valid);
        }

        return ExtractedField<decimal?>.Unreadable(fieldName, original, block.Confidence, block.BlockId);
    }

    internal static ExtractedField<decimal?> ExtractPercentField(
        string fieldName,
        IReadOnlyList<OcrTextBlock> blocks,
        params string[] labels)
    {
        var (original, value, block) = ExtractLabeledField(blocks, labels);
        if (block is null)
            return ExtractedField<decimal?>.Missing(fieldName);

        var cleaned = value?.Replace("%", string.Empty, StringComparison.Ordinal).Trim();
        if (decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out var rate) && rate is >= 0m and <= 100m)
        {
            return new ExtractedField<decimal?>(
                fieldName,
                original,
                rate,
                block.Confidence,
                block.BlockId,
                FieldValidationStatus.Valid);
        }

        return ExtractedField<decimal?>.Unreadable(fieldName, original, block.Confidence, block.BlockId);
    }

    internal static bool TryParseIndianDate(string? raw, out DateOnly date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var match = DateRegex().Match(raw);
        var candidate = match.Success ? match.Value : raw.Trim();

        return DateOnly.TryParseExact(
            candidate,
            IndianDateFormats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out date);
    }

    internal static bool TryParseIndianCurrency(string? raw, out decimal amount)
    {
        amount = 0m;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var match = CurrencyRegex().Match(raw);
        var candidate = match.Success ? match.Groups[1].Value : raw.Trim();
        candidate = candidate.Replace(",", string.Empty, StringComparison.Ordinal).Trim();

        return decimal.TryParse(candidate, NumberStyles.Number, CultureInfo.InvariantCulture, out amount);
    }

    internal static string ComputeIndianFiscalYearCode(DateOnly date)
    {
        var startYear = date.Month >= 4 ? date.Year : date.Year - 1;
        return $"{startYear % 100:D2}{(startYear + 1) % 100:D2}";
    }

    internal static string JoinAllText(IReadOnlyList<OcrTextBlock> blocks) =>
        string.Join("\n", blocks.Select(b => b.Text).Where(t => !string.IsNullOrWhiteSpace(t)));
}
