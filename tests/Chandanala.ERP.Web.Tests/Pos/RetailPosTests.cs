using Chandanala.ERP.Application.Core.Settings;
using Chandanala.ERP.Application.Operations.Sales;
using Chandanala.ERP.Web.Components.Pages.Pos;

namespace Chandanala.ERP.Web.Tests.Pos;

public sealed class RetailPosTests
{
    [Fact]
    public void RetailPosRazor_HasAuthorize_NoDbContext_NoSaveChanges_NoUtf8Bom()
    {
        var path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "src", "Chandanala.ERP.Web", "Components", "Pages", "Pos", "RetailPos.razor"));

        Assert.True(File.Exists(path), $"Expected RetailPos.razor at {path}");

        var bytes = File.ReadAllBytes(path);
        var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        Assert.False(hasBom, "RetailPos.razor must be saved as UTF-8 without BOM.");

        var text = File.ReadAllText(path);
        Assert.Contains("@page \"/pos/retail\"", text);
        Assert.Contains("@attribute [Authorize]", text);
        Assert.DoesNotContain("DbContext", text);
        Assert.DoesNotContain("SaveChanges", text);
        Assert.DoesNotContain("FromSqlRaw", text);
        Assert.Contains("IStoreSettingsService", text);
        Assert.Contains("ISaleWorkflowService", text);
    }

    [Fact]
    public async Task LoadQuickAddSetting_WhenDisabledOrThrows_FailsClosed()
    {
        var stateDisabled = new RetailPosState();
        await stateDisabled.LoadQuickAddSettingAsync(new StubStoreSettingsService(
            new StoreSettingsSnapshot(Guid.NewGuid(), false, null, null, null, true)));
        Assert.False(stateDisabled.QuickAddEnabled);
        Assert.Equal(RetailPosState.QuickAddDisabledMessage, stateDisabled.QuickAddStatusMessage);
        Assert.False(stateDisabled.TryHandleQuickAddInput("/add DOLO 1").Accepted);

        var stateThrows = new RetailPosState();
        await stateThrows.LoadQuickAddSettingAsync(new StubStoreSettingsService(throws: true));
        Assert.False(stateThrows.QuickAddEnabled);
        Assert.Equal(RetailPosState.QuickAddDisabledMessage, stateThrows.QuickAddStatusMessage);
        Assert.False(stateThrows.TryHandleQuickAddInput("/add DOLO 1").Accepted);
    }

    [Fact]
    public async Task LoadQuickAddSetting_WhenEnabled_AllowsQuickAddCommand()
    {
        var state = new RetailPosState();
        await state.LoadQuickAddSettingAsync(new StubStoreSettingsService(
            new StoreSettingsSnapshot(Guid.NewGuid(), true, DateTimeOffset.UtcNow, Guid.NewGuid(), "Admin", false)));

        Assert.True(state.QuickAddEnabled);
        Assert.Null(state.QuickAddStatusMessage);
        Assert.True(state.TryHandleQuickAddInput("/add DOLO 2").Accepted);
    }

    [Fact]
    public void SplitPaymentValidation_EnforcesBalancedLegsAndUpiUtrAndRoundOff()
    {
        var state = new RetailPosState();
        state.Lines.Add(new RetailPosLineDraft
        {
            MedicineId = Guid.NewGuid(),
            MedicineName = "DOLO-650",
            BatchId = Guid.NewGuid(),
            BatchNo = "B1",
            Quantity = 1,
            Rate = 100.30m,
            Mrp = 120m,
            DiscountAmount = 0m,
            GstPercent = 12m,
            IsGstInclusive = false
        });

        // RawTotal = 100.30 + 12.04 = 112.34 -> NetPayable = 112, RoundOff = -0.34
        Assert.Equal(112.34m, state.RawTotal);
        Assert.Equal(112m, state.NetPayable);
        Assert.Equal(-0.34m, state.RoundOff);

        // Unbalanced default payment (0 != 112)
        Assert.False(state.CanCommit);
        Assert.Equal(112m, state.BalanceRemaining);

        // Balanced Cash + UPI without UTR -> rejected
        state.PaymentLegs[0].TenderMode = SplitPaymentValidator.Cash;
        state.PaymentLegs[0].Amount = 50m;
        state.PaymentLegs.Add(new RetailPosPaymentLegDraft
        {
            TenderMode = SplitPaymentValidator.Upi,
            Amount = 62m,
            ReferenceNo = null
        });
        Assert.Equal(112m, state.PaidTotal);
        Assert.False(state.CanCommit);

        // Supply UTR -> valid
        state.PaymentLegs[1].ReferenceNo = "UTR99887766";
        Assert.True(state.CanCommit);

        var cmd = state.BuildCompleteSaleCommand(new StoreSettingsActorContext(Guid.NewGuid(), "pharm", "Pharmacist"));
        Assert.Equal("Split", cmd.PaymentMode);
        Assert.Equal(112m, cmd.GrandTotal);
        Assert.Equal(-0.34m, cmd.RoundOff);
        Assert.NotNull(cmd.Payments);
        Assert.Equal(2, cmd.Payments!.Count);
    }

    private sealed class StubStoreSettingsService(StoreSettingsSnapshot? snapshot = null, bool throws = false)
        : IStoreSettingsService
    {
        public Task<StoreSettingsSnapshot> GetCurrentAsync(CancellationToken ct = default)
        {
            if (throws)
            {
                throw new InvalidOperationException("Simulated outage");
            }

            return Task.FromResult(snapshot!);
        }

        public Task<StoreSettingsSnapshot> SetQuickAddEnabledAsync(UpdateQuickAddToggleCommand command, CancellationToken ct = default)
            => throw new NotSupportedException("Read-only stub");
    }
}
