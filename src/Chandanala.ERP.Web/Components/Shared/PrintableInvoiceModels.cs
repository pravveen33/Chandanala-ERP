using System.Globalization;
using System.Text;
using Chandanala.ERP.Domain.Core;

namespace Chandanala.ERP.Web.Components.Shared;

public sealed record PrintableInvoiceLine(
    string MedicineName,
    string HsnCode,
    string ScheduleCode,
    string BatchNumber,
    string ExpiryDisplay,
    string QuantityDisplay,
    decimal Mrp,
    decimal Rate,
    decimal GstPercent,
    decimal LineTotal);

public sealed record PrintableInvoiceData(
    string InvoiceNumber,
    string DateDisplay,
    string PaymentMode,
    bool IsCancelled,
    bool IsDuplicateReprint,
    string? CustomerName,
    string? CustomerPhone,
    string? PatientName,
    string? DoctorName,
    string? Uhid,
    string? OpdNumber,
    string BilledBy,
    string BilledAtDisplay,
    string PrintedBy,
    string PrintedAtDisplay,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal GstAmount,
    decimal GrandTotal,
    decimal PaidAmount,
    decimal DueAmount,
    IReadOnlyList<PrintableInvoiceLine> Items);

public static class PrintableInvoiceHelpers
{
    public static string BuildPageSizeRule(PrintConfiguration? config)
    {
        var sizeToken = config?.PaperSize switch
        {
            PaperSizeOption.A4 => "A4",
            PaperSizeOption.Thermal80mm => "80mm auto",
            _ => "A5"
        };

        var orientation = config?.PaperSize == PaperSizeOption.Thermal80mm
            ? string.Empty
            : config?.Orientation == PaperOrientation.Portrait
                ? " portrait"
                : " landscape";

        var top = (config?.MarginTopMm ?? 5m).ToString("0.##", CultureInfo.InvariantCulture);
        var right = (config?.MarginRightMm ?? 5m).ToString("0.##", CultureInfo.InvariantCulture);
        var bottom = (config?.MarginBottomMm ?? 5m).ToString("0.##", CultureInfo.InvariantCulture);
        var left = (config?.MarginLeftMm ?? 5m).ToString("0.##", CultureInfo.InvariantCulture);

        return $"@page {{ size: {sizeToken}{orientation}; margin: {top}mm {right}mm {bottom}mm {left}mm; }}";
    }

    public static string ResolveFontScalePx(PrintFontScale? scale) => scale switch
    {
        PrintFontScale.Small => "9.5px",
        PrintFontScale.Large => "12px",
        _ => "10.5px"
    };

    /// <summary>
    /// Generates a compact deterministic inline SVG barcode representation with zero external dependencies.
    /// </summary>
    public static string BuildInlineBarcodeSvg(string? code, int heightPx = 28)
    {
        if (string.IsNullOrWhiteSpace(code))
            return string.Empty;

        var trimmed = code.Trim();
        var bars = new List<int>(trimmed.Length * 4 + 4) { 2, 1, 2 };
        foreach (var ch in trimmed)
        {
            var value = (int)ch;
            bars.Add(1 + (value % 2));
            bars.Add(1 + ((value >> 1) % 2));
            bars.Add(1 + ((value >> 2) % 2));
            bars.Add(1 + ((value >> 3) % 2));
        }
        bars.Add(2);
        bars.Add(1);
        bars.Add(2);

        var totalWidth = bars.Sum();
        var sb = new StringBuilder();
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {totalWidth} {heightPx}\" width=\"{Math.Min(totalWidth * 2, 220)}\" height=\"{heightPx}\" role=\"img\" aria-label=\"Barcode\">");
        var x = 0;
        for (var i = 0; i < bars.Count; i++)
        {
            var w = bars[i];
            if (i % 2 == 0)
            {
                sb.Append($"<rect x=\"{x}\" y=\"0\" width=\"{w}\" height=\"{heightPx}\" fill=\"#101D42\" />");
            }
            x += w;
        }
        sb.Append("</svg>");
        return sb.ToString();
    }
}
