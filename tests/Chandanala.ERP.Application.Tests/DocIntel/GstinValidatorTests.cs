using Chandanala.ERP.Application.DocIntel.Validation;

namespace Chandanala.ERP.Application.Tests.DocIntel;

public sealed class GstinValidatorTests
{
    [Fact]
    public void Validate_ValidGstin_ReturnsValidAndStateCode()
    {
        var first14 = "37AAAAA0000A1Z";
        var check = GstinValidator.ComputeCheckCharacter(first14);
        var valid = first14 + check;

        var result = GstinValidator.Validate($"  {valid.ToLowerInvariant()}  ");

        Assert.True(result.IsValid);
        Assert.Equal(valid, result.NormalizedGstin);
        Assert.Equal("37", result.StateCode);
        Assert.Null(result.Error);
    }

    [Fact]
    public void Validate_ChecksumMismatch_ReportsReadVsExpected()
    {
        var first14 = "27AABCU9603R1Z";
        var expected = GstinValidator.ComputeCheckCharacter(first14);
        var wrong = expected == 'A' ? 'B' : 'A';

        var result = GstinValidator.Validate(first14 + wrong);

        Assert.False(result.IsValid);
        Assert.Equal("27", result.StateCode);
        Assert.Contains($"read '{wrong}'", result.Error);
        Assert.Contains($"expected '{expected}'", result.Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("37AAAAA")]
    public void Validate_BlankOrShortInput_ReturnsInvalid(string? input)
    {
        var result = GstinValidator.Validate(input);
        Assert.False(result.IsValid);
        Assert.NotNull(result.Error);
    }

    [Theory]
    [InlineData("37OOOOO0000A1Z5")]
    [InlineData("37SSSSS0000A1Z5")]
    [InlineData("37BBBBB0000A1Z5")]
    public void Validate_OcrCharSwap_ReturnsFormatOrChecksumHint(string input)
    {
        var result = GstinValidator.Validate(input);
        Assert.False(result.IsValid);
        Assert.NotNull(result.Error);
    }
}
