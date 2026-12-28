using Chandanala.ERP.Domain.Common.Base;
namespace Chandanala.ERP.Domain.Operations.Entities;

public static class SaleStatus
{
    public const string Draft = "Draft";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
    public const string Returned = "Returned";
}
public sealed class Sale : AuditableEntity
{
    private readonly List<SaleItem> _items = new();
    private Sale() { }
    public string InvoiceNumber { get; private set; } = string.Empty;
    public DateOnly SaleDate { get; private set; }
    public string? CustomerName { get; private set; }
    public string? CustomerPhone { get; private set; }
    public string? DoctorName { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal GstAmount { get; private set; }
    public decimal RoundOff { get; private set; }
    public decimal GrandTotal { get; private set; }
    public string PaymentMode { get; private set; } = "Cash";
    public string Status { get; private set; } = SaleStatus.Completed;
    public string? Remarks { get; private set; }
    public string? IdempotencyKey { get; private set; }
    public IReadOnlyCollection<SaleItem> Items => _items.AsReadOnly();
    public static Sale Create(
        string invoiceNumber,
        DateOnly saleDate,
        decimal subtotal,
        decimal discountAmount,
        decimal gstAmount,
        decimal roundOff,
        decimal grandTotal,
        string paymentMode = "Cash",
        string? customerName = null,
        string? customerPhone = null,
        string? doctorName = null,
        string? remarks = null,
        string? idempotencyKey = null,
        string status = SaleStatus.Completed)
    {
        if (string.IsNullOrWhiteSpace(invoiceNumber))
            throw new ArgumentException("Invoice number is required.");

        if (status is not (SaleStatus.Draft or SaleStatus.Completed or SaleStatus.Cancelled or SaleStatus.Returned))
            throw new ArgumentException($"Unsupported sale status '{status}'.", nameof(status));

        var normalizedIdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (normalizedIdempotencyKey is { Length: > 64 })
            throw new ArgumentException("Idempotency key cannot exceed 64 characters.", nameof(idempotencyKey));

        return new Sale
        {
            InvoiceNumber = invoiceNumber.Trim(),
            SaleDate = saleDate,
            CustomerName = customerName?.Trim(),
            CustomerPhone = customerPhone?.Trim(),
            DoctorName = doctorName?.Trim(),
            Subtotal = subtotal,
            DiscountAmount = discountAmount,
            GstAmount = gstAmount,
            RoundOff = roundOff,
            GrandTotal = grandTotal,
            PaymentMode = string.IsNullOrWhiteSpace(paymentMode) ? "Cash" : paymentMode.Trim(),
            Status = status,
            Remarks = remarks?.Trim(),
            IdempotencyKey = normalizedIdempotencyKey
        };
    }
    public void AddItem(SaleItem item) => _items.Add(item);
    public void PromoteDraftToCompleted(string invoiceNumber)
    {
        if (Status != SaleStatus.Draft)
            throw new InvalidOperationException($"Only Draft orders can be converted to Completed sales (current: '{Status}').");
        if (string.IsNullOrWhiteSpace(invoiceNumber))
            throw new ArgumentException("Invoice number is required.", nameof(invoiceNumber));
        InvoiceNumber = invoiceNumber.Trim();
        Status = SaleStatus.Completed;
    }
    public void SetStatus(string status)
    {
        if (status is not (SaleStatus.Draft or SaleStatus.Completed or SaleStatus.Cancelled or SaleStatus.Returned))
            throw new ArgumentException($"Unsupported sale status '{status}'.");
        Status = status;
    }
}
