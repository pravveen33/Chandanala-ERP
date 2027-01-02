using Chandanala.ERP.Application.DocIntel.Validation;

namespace Chandanala.ERP.Application.Tests.DocIntel;

public sealed class MedicineSkuDraftValidatorTests
{
    [Theory]
    [InlineData("3004")]
    [InlineData("300490")]
    [InlineData("30049099")]
    public void Validate_Valid4Or6Or8DigitHsn_Passes(string hsn)
    {
        var result = MedicineSkuDraftValidator.Validate(new MedicineSkuDraftInput(
            Name: "Dolo 650",
            HsnCode: $"  {hsn}  ",
            GstPercent: 12m,
            PackSize: 15,
            Mrp: 35.50m,
            DrugSchedule: "None",
            ScheduleConfirmed: true,
            Manufacturer: "   ",
            GenericName: "",
            Barcode: "  "));

        Assert.True(result.IsValid);
        Assert.Equal(hsn, result.NormalizedHsnCode);
        Assert.Null(result.NormalizedManufacturer);
        Assert.Null(result.NormalizedGenericName);
        Assert.Null(result.NormalizedBarcode);
    }

    [Theory]
    [InlineData("30O4")]
    [InlineData("300")]
    [InlineData("30049")]
    [InlineData("300490991")]
    public void Validate_InvalidHsn_Fails(string hsn)
    {
        var result = MedicineSkuDraftValidator.Validate(new MedicineSkuDraftInput(
            "Test Med", hsn, 12m, 10, 100m, "H", true));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("HSN", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(12)]
    [InlineData(18)]
    [InlineData(28)]
    public void Validate_StandardGstSlabs_Pass(decimal gst)
    {
        var result = MedicineSkuDraftValidator.Validate(new MedicineSkuDraftInput(
            "Test Med", "300490", gst, 10, 100m, "H1", true));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_InvalidGst_ZeroPackSize_NegativeMrp_UnconfirmedSchedule_AllFail()
    {
        var result = MedicineSkuDraftValidator.Validate(new MedicineSkuDraftInput(
            Name: "Bad Med",
            HsnCode: "3004",
            GstPercent: 14m,
            PackSize: 0,
            Mrp: -5m,
            DrugSchedule: "H",
            ScheduleConfirmed: false));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("GST", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Errors, e => e.Contains("PackSize", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Errors, e => e.Contains("MRP", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Errors, e => e.Contains("verification", StringComparison.OrdinalIgnoreCase));
    }
}
