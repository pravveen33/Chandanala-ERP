using System.Security.Cryptography;
using System.Text;
using Chandanala.ERP.Domain.AiFabric.Entities;

namespace Chandanala.ERP.Domain.Tests.AiFabric;

public sealed class AiPromptTemplateTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 25, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Create_ComputesDeterministicSha256OfStaticPrefix()
    {
        const string prefix = "You are a pharmacy document extractor.";
        var expectedHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(prefix))).ToLowerInvariant();

        var template = AiPromptTemplate.Create("docintel.expense", "1.0.0", $"  {prefix}  ", 1024, FixedNow);

        Assert.Equal(prefix, template.StaticPrefixText);
        Assert.Equal(expectedHash, template.ContentSha256);
        Assert.True(template.IsActive);
        Assert.Null(template.ApprovedAt);
    }

    [Theory]
    [InlineData("", "1.0.0", "Prefix")]
    [InlineData("   ", "1.0.0", "Prefix")]
    [InlineData("docintel.expense", "", "Prefix")]
    [InlineData("docintel.expense", "1.0.0", "")]
    [InlineData("docintel.expense", "1.0.0", "   ")]
    public void Create_RejectsBlankTemplateKeyVersionOrStaticPrefix(string key, string version, string prefix)
    {
        Assert.Throws<ArgumentException>(() => AiPromptTemplate.Create(key, version, prefix, 512, FixedNow));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Create_RejectsNonPositiveMaxOutputTokens(int maxOutputTokens)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AiPromptTemplate.Create("docintel.expense", "1.0.0", "Static prefix", maxOutputTokens, FixedNow));
    }

    [Fact]
    public void Approve_EnforcesNonBlankApproverAndCannotBeCalledTwice()
    {
        var template = AiPromptTemplate.Create("docintel.expense", "1.0.0", "Static prefix", 512, FixedNow);

        Assert.Throws<ArgumentException>(() => template.Approve("   ", FixedNow));

        template.Approve("Owner", FixedNow);
        Assert.Equal("Owner", template.ApprovedBy);
        Assert.Equal(FixedNow, template.ApprovedAt);

        Assert.Throws<InvalidOperationException>(() => template.Approve("AnotherOwner", FixedNow.AddMinutes(5)));
    }
}
