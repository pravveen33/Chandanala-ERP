using Chandanala.ERP.Domain.AiFabric.Entities;

namespace Chandanala.ERP.Application.AiFabric;

public sealed record BuiltPrompt(
    Guid TemplateId,
    string TemplateKey,
    string Version,
    string ContentSha256,
    string StaticPrefix,
    string DynamicPayload,
    int MaxOutputTokens);

public interface IPromptPrefixBuilder
{
    BuiltPrompt Build(AiPromptTemplate template, string dynamicPayload);
}
