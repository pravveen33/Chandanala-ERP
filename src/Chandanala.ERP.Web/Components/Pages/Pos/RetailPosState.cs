using Chandanala.ERP.Application.Core.Settings;
using Chandanala.ERP.Application.Operations.Sales;
using Chandanala.ERP.Domain.Operations.Services;

namespace Chandanala.ERP.Web.Components.Pages.Pos;

public sealed class RetailPosLineDraft
{
    public Guid MedicineId { get; set; }
    public string MedicineName { get; set; } = string.Empty;
    public Guid BatchId { get; set; }
    public string BatchNo { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;
    public int UnitsPerStrip { get; set; } = 1;
    public bool IsLooseUnit { get; set; }
    public decimal Rate { get; set; }
    public decimal Mrp { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal GstPercent { get; set; }
    public bool IsGstInclusive { get; set; }

    public int BaseUnits => Quantity;

    public GstBreakdown Breakdown
    {
        get
        {
            var gross = Math.Round(Quantity * Rate, 2, MidpointRounding.AwayFromZero);
            var afterDiscount = Math.Max(0m, gross - Math.Round(DiscountAmount, 2, MidpointRounding.AwayFromZero));
            return IsGstInclusive
                ? RetailPricingCalculator.ExtractInclusiveGst(afterDiscount, GstPercent)
                : RetailPricingCalculator.CalculateExclusiveGst(afterDiscount, GstPercent);
        }
    }

    public decimal TaxableAmount => Breakdown.TaxableAmount;
    public decimal GstAmount => Breakdown.GstAmount;
    public decimal NetAmount => Breakdown.TotalAmount;
}

public sealed class RetailPosPaymentLegDraft
{
    public string TenderMode { get; set; } = SplitPaymentValidator.Cash;
    public decimal Amount { get; set; }
    public decimal? TenderedAmount { get; set; }
    public string? ReferenceNo { get; set; }

    public SalePaymentLegCommand ToCommand() => new(
        TenderMode: TenderMode,
        Amount: Math.Round(Amount, 2, MidpointRounding.AwayFromZero),
        TenderedAmount: TenderedAmount.HasValue
            ? Math.Round(TenderedAmount.Value, 2, MidpointRounding.AwayFromZero)
            : null,
        ReferenceNo: string.IsNullOrWhiteSpace(ReferenceNo) ? null : ReferenceNo.Trim());
}

/// <summary>
/// Deterministic UI state and calculation model for <c>RetailPos.razor</c> (<c>pos-3</c>).
/// Uses <see cref="decimal"/> with <see cref="MidpointRounding.AwayFromZero"/> exclusively
/// and fails closed for <c>/add</c> quick-add when store settings are disabled or unreachable.
/// </summary>
public sealed class RetailPosState
{
    public const string QuickAddDisabledMessage = "Quick-add (/add) disabled";

    public bool QuickAddEnabled { get; private set; }
    public bool QuickAddSettingLoaded { get; private set; }
    public string? QuickAddStatusMessage { get; private set; } = QuickAddDisabledMessage;

    public string CustomerName { get; set; } = "Walk-in Customer";
    public string? CustomerMobile { get; set; }
    public Guid? CustomerId { get; set; }
    public string? DoctorName { get; set; }
    public string? PrescriptionReference { get; set; }
    public string IdempotencyKey { get; private set; } = Guid.NewGuid().ToString("N");

    public List<RetailPosLineDraft> Lines { get; } = [];
    public List<RetailPosPaymentLegDraft> PaymentLegs { get; } =
    [
        new RetailPosPaymentLegDraft { TenderMode = SplitPaymentValidator.Cash, Amount = 0m }
    ];

    public decimal Subtotal => Math.Round(Lines.Sum(l => l.TaxableAmount), 2, MidpointRounding.AwayFromZero);
    public decimal DiscountTotal => Math.Round(Lines.Sum(l => l.DiscountAmount), 2, MidpointRounding.AwayFromZero);
    public decimal GstTotal => Math.Round(Lines.Sum(l => l.GstAmount), 2, MidpointRounding.AwayFromZero);
    public decimal RawTotal => Math.Round(Lines.Sum(l => l.NetAmount), 2, MidpointRounding.AwayFromZero);
    public decimal NetPayable => Math.Round(RawTotal, 0, MidpointRounding.AwayFromZero);
    public decimal RoundOff => Math.Round(NetPayable - RawTotal, 2, MidpointRounding.AwayFromZero);
    public decimal PaidTotal => Math.Round(PaymentLegs.Sum(p => p.Amount), 2, MidpointRounding.AwayFromZero);
    public decimal BalanceRemaining => Math.Round(NetPayable - PaidTotal, 2, MidpointRounding.AwayFromZero);

    public async Task LoadQuickAddSettingAsync(IStoreSettingsService service, CancellationToken ct = default)
    {
        QuickAddEnabled = false;
        QuickAddSettingLoaded = true;

        try
        {
            var snapshot = await service.GetCurrentAsync(ct).ConfigureAwait(false);
            if (snapshot is not null && snapshot.AllowQuickAddEnabled)
            {
                QuickAddEnabled = true;
                QuickAddStatusMessage = null;
            }
            else
            {
                QuickAddEnabled = false;
                QuickAddStatusMessage = QuickAddDisabledMessage;
            }
        }
        catch
        {
            QuickAddEnabled = false;
            QuickAddStatusMessage = QuickAddDisabledMessage;
        }
    }

    public (bool Accepted, string Message) TryHandleQuickAddInput(string? input)
    {
        if (!QuickAddEnabled)
        {
            return (false, "Quick-add (/add) is disabled for this store. An Admin or Pharmacist can change it in /settings/store.");
        }

        if (string.IsNullOrWhiteSpace(input))
        {
            return (false, "Enter /add command or item query.");
        }

        var trimmed = input.Trim();
        if (trimmed.StartsWith("/add", StringComparison.OrdinalIgnoreCase))
        {
            return (true, $"Quick-add command accepted: {trimmed}");
        }

        return (false, "Prefix command with /add to use quick-add mode.");
    }

    public void AddPaymentLeg(string tenderMode = SplitPaymentValidator.Upi)
    {
        var remaining = BalanceRemaining > 0m ? BalanceRemaining : 0m;
        PaymentLegs.Add(new RetailPosPaymentLegDraft
        {
            TenderMode = tenderMode,
            Amount = remaining
        });
    }

    public void RemovePaymentLeg(int index)
    {
        if (PaymentLegs.Count > 1 && index >= 0 && index < PaymentLegs.Count)
        {
            PaymentLegs.RemoveAt(index);
        }
    }

    public IReadOnlyList<SalePaymentLegCommand> ToPaymentLegCommands() =>
        PaymentLegs.Select(p => p.ToCommand()).ToList();

    public string? GetValidationError()
    {
        if (Lines.Count == 0)
        {
            return "Add at least one line item before posting.";
        }

        if (NetPayable <= 0m)
        {
            return "Net payable must be greater than zero.";
        }

        if (PaidTotal != NetPayable)
        {
            return $"Paid total ({PaidTotal:N2}) must equal Net Payable ({NetPayable:N2}).";
        }

        try
        {
            _ = SplitPaymentValidator.ValidateAndNormalize(ToPaymentLegCommands(), NetPayable, CustomerId);
            return null;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    public bool CanCommit => GetValidationError() is null;

    public void ResetDraft()
    {
        Lines.Clear();
        PaymentLegs.Clear();
        PaymentLegs.Add(new RetailPosPaymentLegDraft { TenderMode = SplitPaymentValidator.Cash, Amount = 0m });
        CustomerName = "Walk-in Customer";
        CustomerMobile = null;
        CustomerId = null;
        DoctorName = null;
        PrescriptionReference = null;
        IdempotencyKey = Guid.NewGuid().ToString("N");
    }

    public CompleteSaleCommand BuildCompleteSaleCommand(StoreSettingsActorContext actor)
    {
        var error = GetValidationError();
        if (error is not null)
        {
            throw new InvalidOperationException(error);
        }

        var paymentCommands = ToPaymentLegCommands();
        var paymentMode = paymentCommands.Count == 1
            ? paymentCommands[0].TenderMode
            : "Split";

        var lineCommands = Lines.Select(l => new CompleteSaleLineCommand(
            MedicineId: l.MedicineId,
            MedicineName: l.MedicineName,
            BatchId: l.BatchId,
            BatchNo: l.BatchNo,
            Quantity: l.Quantity,
            BaseUnits: l.BaseUnits,
            UnitsPerStrip: l.UnitsPerStrip,
            IsLooseUnit: l.IsLooseUnit,
            Rate: l.Rate,
            Mrp: l.Mrp,
            DiscountAmount: l.DiscountAmount,
            GstPercent: l.GstPercent,
            NetAmount: l.NetAmount,
            IsGstInclusive: l.IsGstInclusive)).ToList();

        return new CompleteSaleCommand(
            IdempotencyKey: IdempotencyKey,
            PaymentMode: paymentMode,
            CustomerName: string.IsNullOrWhiteSpace(CustomerName) ? "Walk-in Customer" : CustomerName.Trim(),
            CustomerMobile: string.IsNullOrWhiteSpace(CustomerMobile) ? null : CustomerMobile.Trim(),
            DoctorName: string.IsNullOrWhiteSpace(DoctorName) ? null : DoctorName.Trim(),
            PrescriptionReference: string.IsNullOrWhiteSpace(PrescriptionReference) ? null : PrescriptionReference.Trim(),
            Subtotal: Subtotal,
            DiscountAmount: DiscountTotal,
            GstAmount: GstTotal,
            RoundOff: RoundOff,
            GrandTotal: NetPayable,
            Lines: lineCommands,
            ActorUserId: actor.UserId ?? Guid.Empty,
            ActorUserName: actor.UserName ?? string.Empty,
            ActorRole: actor.Role ?? string.Empty,
            VerifiedByPharmacistId: string.Equals(actor.Role, "Pharmacist", StringComparison.OrdinalIgnoreCase)
                ? actor.UserId
                : null,
            CustomerId: CustomerId,
            Payments: paymentCommands);
    }
}
