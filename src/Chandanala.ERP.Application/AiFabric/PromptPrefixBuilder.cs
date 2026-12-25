using Chandanala.ERP.Domain.AiFabric.Entities;

namespace Chandanala.ERP.Application.AiFabric;

public sealed class PromptPrefixBuilder : IPromptPrefixBuilder
{
    public BuiltPrompt Build(AiPromptTemplate template, string dynamicPayload)
    {
        ArgumentNullException.ThrowIfNull(template);

        if (!template.IsActive)
            throw new InvalidOperationException($"Prompt template '{template.TemplateKey}@{template.Version}' is inactive.");

        if (string.IsNullOrWhiteSpace(template.ApprovedBy) || template.ApprovedAt is null)
            throw new InvalidOperationException(
                $"Prompt template '{template.TemplateKey}@{template.Version}' is not approved (No Approval = No Execution).");

        return new BuiltPrompt(
            TemplateId: template.Id,
            TemplateKey: template.TemplateKey,
            Version: template.Version,
            ContentSha256: template.ContentSha256,
            StaticPrefix: template.StaticPrefixText,
            DynamicPayload: dynamicPayload ?? string.Empty,
            MaxOutputTokens: template.MaxOutputTokens);
    }
}
