using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Tests.Finance;

public sealed class PaymentAndReceiptVoucherTests
{
    private static readonly DateOnly VoucherDate = new(2026, 7, 15);
    private static readonly DateTimeOffset FixedUtc = new(2026, 7, 15, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Create_WhenTotalAmountNotPositive_Throws(decimal amount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PaymentVoucher.Create("PAY-2026-0001", Guid.NewGuid(), VoucherDate, SettlementPaymentMode.BankTransfer, amount));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ReceiptVoucher.Create("REC-2026-0001", Guid.NewGuid(), VoucherDate, SettlementPaymentMode.Upi, amount));
    }

    [Fact]
    public void AddAllocation_WhenExceedingTotalAmount_Throws()
    {
        var pay = PaymentVoucher.Create("PAY-2026-0002", Guid.NewGuid(), VoucherDate, SettlementPaymentMode.BankTransfer, 1000m);
        pay.AddAllocation(PaymentAllocationTargetType.PurchaseInvoice, Guid.NewGuid(), 600m, "PINV-01");

        Assert.Throws<InvalidOperationException>(() =>
            pay.AddAllocation(PaymentAllocationTargetType.PurchaseInvoice, Guid.NewGuid(), 401m, "PINV-02"));

        var rec = ReceiptVoucher.Create("REC-2026-0002", Guid.NewGuid(), VoucherDate, SettlementPaymentMode.Cash, 500m);
        rec.AddAllocation(ReceiptAllocationTargetType.SalesInvoice, Guid.NewGuid(), 300m, "SINV-01");

        Assert.Throws<InvalidOperationException>(() =>
            rec.AddAllocation(ReceiptAllocationTargetType.SalesInvoice, Guid.NewGuid(), 201m, "SINV-02"));
    }

    [Fact]
    public void MarkSettled_WithoutPriorApproval_Throws()
    {
        var pay = PaymentVoucher.Create("PAY-2026-0003", Guid.NewGuid(), VoucherDate, SettlementPaymentMode.Cheque, 1000m);
        Assert.Throws<InvalidOperationException>(() => pay.MarkSettled("cashier", Guid.NewGuid(), FixedUtc));

        pay.SubmitForApproval();
        Assert.Throws<InvalidOperationException>(() => pay.MarkSettled("cashier", Guid.NewGuid(), FixedUtc));

        var rec = ReceiptVoucher.Create("REC-2026-0003", Guid.NewGuid(), VoucherDate, SettlementPaymentMode.Upi, 1000m);
        Assert.Throws<InvalidOperationException>(() => rec.MarkSettled("cashier", Guid.NewGuid(), FixedUtc));

        rec.SubmitForApproval();
        Assert.Throws<InvalidOperationException>(() => rec.MarkSettled("cashier", Guid.NewGuid(), FixedUtc));
    }

    [Fact]
    public void ApprovedOrSettledVoucher_EnforcesImmutabilityAndBlocksCancelAfterSettle()
    {
        var pay = PaymentVoucher.Create("PAY-2026-0004", Guid.NewGuid(), VoucherDate, SettlementPaymentMode.BankTransfer, 1000m);
        pay.SubmitForApproval();
        pay.Approve("finance-mgr", FixedUtc);

        Assert.Throws<InvalidOperationException>(() =>
            pay.AddAllocation(PaymentAllocationTargetType.PurchaseInvoice, Guid.NewGuid(), 100m));

        pay.MarkSettled("treasury-op", Guid.NewGuid(), FixedUtc.AddMinutes(5));
        Assert.Equal(SettlementVoucherStatus.Settled, pay.Status);
        Assert.Throws<InvalidOperationException>(() =>
            pay.AddAllocation(PaymentAllocationTargetType.Advance, Guid.NewGuid(), 100m));
        Assert.Throws<InvalidOperationException>(() => pay.Cancel("mistake"));

        var rec = ReceiptVoucher.Create("REC-2026-0004", Guid.NewGuid(), VoucherDate, SettlementPaymentMode.Upi, 1000m);
        rec.Approve("finance-mgr", FixedUtc);
        Assert.Throws<InvalidOperationException>(() =>
            rec.AddAllocation(ReceiptAllocationTargetType.SalesInvoice, Guid.NewGuid(), 100m));

        rec.MarkSettled("treasury-op", Guid.NewGuid(), FixedUtc.AddMinutes(5));
        Assert.Equal(SettlementVoucherStatus.Settled, rec.Status);
        Assert.Throws<InvalidOperationException>(() => rec.Cancel("mistake"));
    }

    [Fact]
    public void PartialAllocation_LeavesValidUnallocatedAdvanceBalance()
    {
        var pay = PaymentVoucher.Create("PAY-2026-0005", Guid.NewGuid(), VoucherDate, SettlementPaymentMode.BankTransfer, 1500m);
        pay.AddAllocation(PaymentAllocationTargetType.PurchaseInvoice, Guid.NewGuid(), 900m, "PINV-09");

        Assert.Equal(900m, pay.AllocatedAmount);
        Assert.Equal(600m, pay.UnallocatedAmount);

        var rec = ReceiptVoucher.Create("REC-2026-0005", Guid.NewGuid(), VoucherDate, SettlementPaymentMode.Upi, 2000m);
        rec.AddAllocation(ReceiptAllocationTargetType.SalesInvoice, Guid.NewGuid(), 1250m, "SINV-15");

        Assert.Equal(1250m, rec.AllocatedAmount);
        Assert.Equal(750m, rec.UnallocatedAmount);
    }
}
