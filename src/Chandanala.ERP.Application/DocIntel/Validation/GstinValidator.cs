using System.Text.RegularExpressions;

namespace Chandanala.ERP.Application.DocIntel.Validation;

public sealed record GstinValidationResult(
    bool IsValid,
    string NormalizedGstin,
    string? StateCode,
    string? Error);

/// <summary>
/// Pure, zero-dependency deterministic Indian GSTIN validator (15-char format + mod-36 checksum).
/// </summary>
public static partial class GstinValidator
{
    private const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    [GeneratedRegex(@"^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$", RegexOptions.CultureInvariant)]
    private static partial Regex GstinFormatRegex();

    public static GstinValidationResult Validate(string? rawGstin)
    {
        if (string.IsNullOrWhiteSpace(rawGstin))
        {
            return new GstinValidationResult(
                IsValid: false,
                NormalizedGstin: string.Empty,
                StateCode: null,
                Error: "GSTIN is required (15 characters).");
        }

        var normalized = rawGstin.Trim().ToUpperInvariant();
        if (normalized.Length != 15)
        {
            return new GstinValidationResult(
                IsValid: false,
                NormalizedGstin: normalized,
                StateCode: normalized.Length >= 2 && char.IsDigit(normalized[0]) && char.IsDigit(normalized[1])
                    ? normalized[..2]
                    : null,
                Error: $"GSTIN must be 15 characters (got {normalized.Length}).");
        }

        if (!GstinFormatRegex().IsMatch(normalized))
        {
            var hint = BuildOcrSwapHint(normalized);
            var suffix = string.IsNullOrEmpty(hint) ? string.Empty : $" {hint}";
            return new GstinValidationResult(
                IsValid: false,
                NormalizedGstin: normalized,
                StateCode: char.IsDigit(normalized[0]) && char.IsDigit(normalized[1]) ? normalized[..2] : null,
                Error: $"GSTIN format invalid for '{normalized}'.{suffix}");
        }

        var expectedCheckChar = ComputeCheckCharacter(normalized.AsSpan(0, 14));
        var actualCheckChar = normalized[14];
        if (actualCheckChar != expectedCheckChar)
        {
            var swapNote = IsCommonOcrSwap(actualCheckChar, expectedCheckChar)
                ? $" Possible OCR swap ({actualCheckChar} vs {expectedCheckChar})."
                : string.Empty;

            return new GstinValidationResult(
                IsValid: false,
                NormalizedGstin: normalized,
                StateCode: normalized[..2],
                Error: $"GSTIN checksum mismatch: read '{actualCheckChar}', expected '{expectedCheckChar}'.{swapNote}");
        }

        return new GstinValidationResult(
            IsValid: true,
            NormalizedGstin: normalized,
            StateCode: normalized[..2],
            Error: null);
    }

    public static char ComputeCheckCharacter(ReadOnlySpan<char> first14Chars)
    {
        if (first14Chars.Length != 14)
        {
            throw new ArgumentException("Exactly 14 characters are required to compute GSTIN check character.", nameof(first14Chars));
        }

        var sum = 0;
        for (var i = 0; i < 14; i++)
        {
            var charValue = Alphabet.IndexOf(first14Chars[i]);
            if (charValue < 0)
            {
                throw new ArgumentException($"Invalid GSTIN character '{first14Chars[i]}' at index {i}.", nameof(first14Chars));
            }

            var factor = (i % 2 == 0) ? 1 : 2;
            var product = charValue * factor;
            sum += (product / 36) + (product % 36);
        }

        var remainder = sum % 36;
        var checkIndex = (36 - remainder) % 36;
        return Alphabet[checkIndex];
    }

    private static bool IsCommonOcrSwap(char a, char b) =>
        (a == '0' && b == 'O') || (a == 'O' && b == '0') ||
        (a == '5' && b == 'S') || (a == 'S' && b == '5') ||
        (a == '8' && b == 'B') || (a == 'B' && b == '8');

    private static string BuildOcrSwapHint(string normalized)
    {
        if (normalized.Contains('O') || normalized.Contains('S') || normalized.Contains('B'))
        {
            return "Check for common OCR swaps (0/O, 5/S, 8/B).";
        }

        return string.Empty;
    }
}
