using Chandanala.ERP.Domain.Operations.Entities;

namespace Chandanala.ERP.Domain.Tests.Operations;

public sealed class InvoiceSequenceAndIdempotencyTests
{
    [Fact]
    public void InvoiceSequence_AllocateNext_IsMonotonicAndZeroPadded()
    {
        var sequence = InvoiceSequence.Create("inv", "20261227");

        Assert.Equal("INV-20261227-0001", sequence.AllocateNext());
        Assert.Equal("INV-20261227-0002", sequence.AllocateNext());
        Assert.Equal("INV-20261227-0003", sequence.AllocateNext());
        Assert.Equal(4, sequence.NextNumber);
    }

    [Fact]
    public void InvoiceSequence_FormatInvoiceNumber_ValidatesInputs()
    {
        Assert.Equal("INV-20261227-0042", InvoiceSequence.FormatInvoiceNumber("inv", "20261227", 42));
        Assert.Equal("INV-20261227-12345", InvoiceSequence.FormatInvoiceNumber("INV", "20261227", 12345));

        Assert.Throws<ArgumentException>(() => InvoiceSequence.FormatInvoiceNumber("", "20261227", 1));
        Assert.Throws<ArgumentException>(() => InvoiceSequence.FormatInvoiceNumber("INV", " ", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => InvoiceSequence.FormatInvoiceNumber("INV", "20261227", 0));
    }

    [Fact]
    public void Sale_Create_StoresAndValidatesIdempotencyKey()
    {
        var key = Guid.NewGuid().ToString("N");
        var sale = Sale.Create(
            invoiceNumber: "INV-20261227-0001",
            saleDate: new DateOnly(2026, 12, 27),
            subtotal: 100m,
            discountAmount: 0m,
            gstAmount: 12m,
            roundOff: 0m,
            grandTotal: 112m,
            idempotencyKey: $"  {key}  ");

        Assert.Equal(key, sale.IdempotencyKey);

        var blankKeySale = Sale.Create(
            invoiceNumber: "INV-20261227-0002",
            saleDate: new DateOnly(2026, 12, 27),
            subtotal: 50m,
            discountAmount: 0m,
            gstAmount: 6m,
            roundOff: 0m,
            grandTotal: 56m,
            idempotencyKey: "   ");

        Assert.Null(blankKeySale.IdempotencyKey);

        var tooLong = new string('a', 65);
        Assert.Throws<ArgumentException>(() => Sale.Create(
            invoiceNumber: "INV-20261227-0003",
            saleDate: new DateOnly(2026, 12, 27),
            subtotal: 10m,
            discountAmount: 0m,
            gstAmount: 0m,
            roundOff: 0m,
            grandTotal: 10m,
            idempotencyKey: tooLong));
    }

    [Theory]
    [InlineData(2026, 4, 1, "2026/27")]
    [InlineData(2026, 12, 29, "2026/27")]
    [InlineData(2027, 1, 1, "2026/27")]
    [InlineData(2027, 3, 31, "2026/27")]
    [InlineData(2027, 4, 1, "2027/28")]
    [InlineData(2024, 3, 31, "2023/24")]
    public void InvoiceSequence_ResolveIndianFiscalYearKey_RespectsAprilToMarchBoundary(
        int year,
        int month,
        int day,
        string expected)
    {
        Assert.Equal(expected, InvoiceSequence.ResolveIndianFiscalYearKey(new DateOnly(year, month, day)));
    }

    [Fact]
    public void InvoiceSequence_FormatFiscalYearInvoiceNumber_MatchesRaintechPatternAndValidatesInputs()
    {
        Assert.Equal("SINV-0001-2026/27", InvoiceSequence.FormatFiscalYearInvoiceNumber("sinv", "2026/27", 1));
        Assert.Equal("PINV-0237-2024/25", InvoiceSequence.FormatFiscalYearInvoiceNumber(InvoiceSequence.PurchasePrefix, "2024/25", 237));
        Assert.Equal("SINV-12345-2026/27", InvoiceSequence.FormatFiscalYearInvoiceNumber(InvoiceSequence.SalesPrefix, "2026/27", 12345));

        Assert.Throws<ArgumentException>(() => InvoiceSequence.FormatFiscalYearInvoiceNumber("", "2026/27", 1));
        Assert.Throws<ArgumentException>(() => InvoiceSequence.FormatFiscalYearInvoiceNumber("SINV", " ", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => InvoiceSequence.FormatFiscalYearInvoiceNumber("PINV", "2026/27", 0));
    }
}
