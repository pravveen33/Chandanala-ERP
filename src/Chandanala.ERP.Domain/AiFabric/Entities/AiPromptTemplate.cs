using System.Security.Cryptography;
using System.Text;
using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.AiFabric.Entities;

public sealed class AiPromptTemplate : AuditableEntity
{
    private AiPromptTemplate()
    {
    }

    public string TemplateKey { get; private set; } = string.Empty;

    public string Version { get; private set; } = string.Empty;

    public string StaticPrefixText { get; private set; } = string.Empty;

    public string ContentSha256 { get; private set; } = string.Empty;

    public int MaxOutputTokens { get; private set; }

    public bool IsActive { get; private set; } = true;

    public string? ApprovedBy { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static AiPromptTemplate Create(
        string templateKey,
        string version,
        string staticPrefixText,
        int maxOutputTokens,
        DateTimeOffset createdAt,
        bool isActive = true)
    {
        if (string.IsNullOrWhiteSpace(templateKey))
            throw new ArgumentException("TemplateKey is required.", nameof(templateKey));

        if (string.IsNullOrWhiteSpace(version))
            throw new ArgumentException("Version is required.", nameof(version));

        if (string.IsNullOrWhiteSpace(staticPrefixText))
            throw new ArgumentException("StaticPrefixText is required.", nameof(staticPrefixText));

        if (maxOutputTokens <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxOutputTokens), "MaxOutputTokens must be greater than zero.");

        var normalizedPrefix = staticPrefixText.Trim();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedPrefix))).ToLowerInvariant();

        return new AiPromptTemplate
        {
            TemplateKey = templateKey.Trim(),
            Version = version.Trim(),
            StaticPrefixText = normalizedPrefix,
            ContentSha256 = hash,
            MaxOutputTokens = maxOutputTokens,
            IsActive = isActive,
            CreatedAt = createdAt
        };
    }

    public void Approve(string approvedBy, DateTimeOffset approvedAt)
    {
        if (string.IsNullOrWhiteSpace(approvedBy))
            throw new ArgumentException("ApprovedBy is required.", nameof(approvedBy));

        if (ApprovedAt is not null)
            throw new InvalidOperationException("Prompt template is already approved.");

        ApprovedBy = approvedBy.Trim();
        ApprovedAt = approvedAt;
    }

    public void Deactivate() => IsActive = false;
}
