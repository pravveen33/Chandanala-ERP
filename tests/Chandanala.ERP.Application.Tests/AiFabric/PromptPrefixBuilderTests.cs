using Chandanala.ERP.Application.AiFabric;
using Chandanala.ERP.Domain.AiFabric.Entities;

namespace Chandanala.ERP.Application.Tests.AiFabric;

public sealed class PromptPrefixBuilderTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 25, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Build_RejectsUnapprovedTemplate()
    {
        var builder = new PromptPrefixBuilder();
        var template = AiPromptTemplate.Create("docintel.expense", "1.0.0", "Static instructions", 1024, FixedNow);

        var ex = Assert.Throws<InvalidOperationException>(() => builder.Build(template, "{\"bill\": 1}"));

        Assert.Contains("approved", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Build_RejectsInactiveTemplate()
    {
        var builder = new PromptPrefixBuilder();
        var template = AiPromptTemplate.Create("docintel.expense", "1.0.0", "Static instructions", 1024, FixedNow);
        template.Approve("Owner", FixedNow);
        template.Deactivate();

        var ex = Assert.Throws<InvalidOperationException>(() => builder.Build(template, "{\"bill\": 1}"));

        Assert.Contains("inactive", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Build_PreservesStaticPrefixVerbatimWithoutDynamicContent()
    {
        var builder = new PromptPrefixBuilder();
        const string staticPrefix = "Extract invoice fields strictly as JSON.";
        const string dynamicPayload = "{\"vendor\":\"Shaarada\",\"requestId\":\"REQ-999\"}";

        var template = AiPromptTemplate.Create("docintel.expense", "1.0.0", staticPrefix, 2048, FixedNow);
        template.Approve("Owner", FixedNow);

        var built = builder.Build(template, dynamicPayload);

        Assert.Equal(template.Id, built.TemplateId);
        Assert.Equal("docintel.expense", built.TemplateKey);
        Assert.Equal("1.0.0", built.Version);
        Assert.Equal(template.ContentSha256, built.ContentSha256);
        Assert.Equal(staticPrefix, built.StaticPrefix);
        Assert.DoesNotContain("REQ-999", built.StaticPrefix, StringComparison.Ordinal);
        Assert.Equal(dynamicPayload, built.DynamicPayload);
        Assert.Equal(2048, built.MaxOutputTokens);
    }
}
